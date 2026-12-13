using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace SilentHillPort.Core
{
    public enum OriginalGame
    {
        Orphan,
        Orphan2,
        Orphan3
    }

    public sealed class OriginalGameUnpackResult
    {
        public int JarFileCount { get; }
        public int ChunkCount { get; }
        public int ChunkResourceCount { get; }
        public int FilesInstalled { get; }
        public int AudioMapEntriesAdded { get; internal set; }
        public string AudioMapWarning { get; internal set; }

        internal OriginalGameUnpackResult(int jarFileCount, int chunkCount, int chunkResourceCount, int filesInstalled)
        {
            JarFileCount = jarFileCount;
            ChunkCount = chunkCount;
            ChunkResourceCount = chunkResourceCount;
            FilesInstalled = filesInstalled;
        }
    }

    public static partial class OriginalGameUnpacker
    {
        private static readonly UTF8Encoding ResourceEncoding = new UTF8Encoding(false, true);
        private static readonly char[] ForbiddenFileCharacters = { '<', '>', '"', '|', '?', '*', '\\' };
        private const long MaxArchiveContents = 128L * 1024 * 1024;

        /// <summary>
        /// Imports an original game JAR into the external GameData directory.
        /// Run on a worker thread if called from a responsive in-game importer.
        /// </summary>
        public static OriginalGameUnpackResult Unpack(string jarPath, string gameDataRoot, OriginalGame game)
        {
            if (game != OriginalGame.Orphan && game != OriginalGame.Orphan2 && game != OriginalGame.Orphan3)
            {
                throw new ArgumentOutOfRangeException(nameof(game));
            }

            string root = Path.GetFullPath(Path.Combine(gameDataRoot, "."));
            Directory.CreateDirectory(root);
            RejectLink(root);

            string stage = Path.Combine(root, ".orphan-import-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);

            try
            {
                var result = UnpackToStage(jarPath, root, stage, game);
                try
                {
                    result.AudioMapEntriesAdded = OverrideConfigurationInitializer.InitializeTitle(root, (int)game,
                        warning: message => result.AudioMapWarning = message);
                    OverrideConfigurationInitializer.InitializeShared(root,
                        warning: message => result.AudioMapWarning = message);
                }
                catch (Exception ex) { result.AudioMapWarning = ex.Message; }
                return result;
            }
            finally
            {
                Directory.Delete(stage, true);
            }
        }

        private static OriginalGameUnpackResult UnpackToStage(
            string jarPath, string root, string stage, OriginalGame game)
        {
            bool orphan3 = game == OriginalGame.Orphan3;
            bool sequel = game == OriginalGame.Orphan2;
            string chunkPrefix = sequel ? "a/" : "sh/";
            string jarPrefix = orphan3 ? "sh3/raw/" : sequel ? "sh2/" : "";
            string resourcePrefix = sequel ? "sh2/" : "sh/";
            var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            int jarFiles = 0;
            int chunks = 0;
            int chunkResources = 0;
            long archiveSize = 0;

            using (FileStream jar = File.OpenRead(jarPath))
            {
                if (orphan3)
                {
                    VerifyOrphan3Build(jar);
                }

                using var archive = new ZipArchive(jar, ZipArchiveMode.Read);
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (entry.FullName.EndsWith("/", StringComparison.Ordinal))
                    {
                        if (entry.Length != 0)
                        {
                            throw new InvalidDataException("Directory entry contains data: " + entry.FullName);
                        }

                        continue;
                    }

                    if (entry.Length > MaxArchiveContents - archiveSize)
                    {
                        throw new InvalidDataException("The expanded JAR exceeds the import size limit.");
                    }

                    archiveSize += entry.Length;
                    string relative = jarPrefix + PortablePath(entry.FullName, false);
                    string destination = AddFile(stage, relative, files);
                    using (Stream input = entry.Open())
                    using (FileStream output = File.Open(destination, FileMode.CreateNew))
                    {
                        input.CopyTo(output);
                        if (output.Length != entry.Length)
                        {
                            throw new InvalidDataException("Unexpected JAR entry length: " + entry.FullName);
                        }
                    }

                    jarFiles++;
                    if (!orphan3 && IsChunk(entry.FullName))
                    {
                        chunkResources += UnpackChunk(destination, entry.FullName, chunkPrefix, resourcePrefix, stage, files);
                        chunks++;
                    }
                }
            }

            if (orphan3)
            {
                int slots = ExpandOrphan3(stage, files);
                return new OriginalGameUnpackResult(jarFiles, 2, slots, InstallFiles(root, files));
            }

            string languageBank = sequel ? "sh2/lan/en.lan" : "sh/lan/en.lan";
            if (chunks == 0 || !files.ContainsKey(resourcePrefix + "rom/setup.bin") ||
                !files.ContainsKey(resourcePrefix + "scr/setupScript.bin") || !files.ContainsKey(languageBank))
            {
                throw new InvalidDataException("The JAR is missing resources required by the selected game.");
            }

            int installed = InstallFiles(root, files);
            return new OriginalGameUnpackResult(jarFiles, chunks, chunkResources, installed);
        }

        private static bool IsChunk(string name)
        {
            return name.StartsWith("chunks/", StringComparison.Ordinal) &&
                name.EndsWith(".bin", StringComparison.Ordinal) &&
                name.IndexOf('/', "chunks/".Length) < 0;
        }

        private static int UnpackChunk(string path, string archiveName, string sourcePrefix,
            string destinationPrefix, string stage, Dictionary<string, string> files)
        {
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    int count = reader.ReadByte();
                    for (int index = 0; index < count; index++)
                    {
                        string name = ResourceEncoding.GetString(ReadExactly(reader, reader.ReadByte()));
                        if (!name.StartsWith(sourcePrefix, StringComparison.Ordinal))
                        {
                            throw new InvalidDataException("Unexpected resource root for the selected game: " + name);
                        }

                        int length = (reader.ReadByte() << 8) | reader.ReadByte();
                        string logicalName = name.Substring(sourcePrefix.Length);
                        string relative = destinationPrefix + PortablePath(logicalName, true);
                        string destination = AddFile(stage, relative, files);
                        File.WriteAllBytes(destination, ReadExactly(reader, length));
                    }

                    if (reader.BaseStream.Position != reader.BaseStream.Length)
                    {
                        throw new InvalidDataException("Unexpected data after the last chunk resource.");
                    }

                    return count;
                }
            }
            catch (Exception exception) when (exception is EndOfStreamException ||
                exception is InvalidDataException || exception is DecoderFallbackException)
            {
                throw new InvalidDataException("Invalid chunk " + archiveName + ": " + exception.Message, exception);
            }
        }

        private static byte[] ReadExactly(BinaryReader reader, int length)
        {
            byte[] bytes = reader.ReadBytes(length);
            if (bytes.Length != length)
            {
                throw new EndOfStreamException("The resource ends before its declared length.");
            }

            return bytes;
        }

        private static string PortablePath(string name, bool chunkResource)
        {
            string[] parts = name.Split('/');
            for (int index = 0; index < parts.Length; index++)
            {
                string part = parts[index];
                bool logicalKey = chunkResource && parts.Length == 1 &&
                    part.StartsWith("sysVarName:", StringComparison.Ordinal);
                if (logicalKey)
                {
                    part = part.Replace("%", "%25").Replace(":", "%3A");
                }

                if (part.Length == 0 || part.EndsWith(".", StringComparison.Ordinal) ||
                    part.EndsWith(" ", StringComparison.Ordinal) || part.IndexOf(':') >= 0 ||
                    part.IndexOfAny(ForbiddenFileCharacters) >= 0 || Array.Exists(part.ToCharArray(), char.IsControl) ||
                    IsDeviceName(part))
                {
                    throw new InvalidDataException("Invalid resource path: " + name);
                }

                parts[index] = part;
            }

            return string.Join("/", parts);
        }

        private static bool IsDeviceName(string part)
        {
            string stem = part.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
            return stem == "CON" || stem == "PRN" || stem == "AUX" || stem == "NUL" ||
                (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                    stem.StartsWith("LPT", StringComparison.Ordinal)) &&
                    "0123456789¹²³".IndexOf(stem[3]) >= 0);
        }

        private static string AddFile(string stage, string relative, Dictionary<string, string> files)
        {
            if (files.ContainsKey(relative))
            {
                throw new InvalidDataException("Two resources resolve to the same file: " + relative);
            }

            string path = Path.Combine(stage, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            files.Add(relative, path);
            return path;
        }

        private static int InstallFiles(string root, Dictionary<string, string> files)
        {
            var missing = new List<KeyValuePair<string, string>>();
            foreach (KeyValuePair<string, string> file in files)
            {
                string target = Path.GetFullPath(Path.Combine(root, file.Key));
                for (string parent = target; !string.IsNullOrEmpty(parent) && parent != root;
                    parent = Path.GetDirectoryName(parent))
                {
                    RejectLink(parent);
                }

                if (Directory.Exists(target))
                {
                    throw new IOException("A directory already exists at the file path: " + target);
                }

                if (File.Exists(target))
                {
                    if (!SameContents(file.Value, target))
                    {
                        throw new IOException("An existing file has different contents: " + target);
                    }
                }
                else
                {
                    missing.Add(new KeyValuePair<string, string>(target, file.Value));
                }
            }

            var installed = new List<string>();
            try
            {
                foreach (KeyValuePair<string, string> file in missing)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(file.Key));
                    File.Move(file.Value, file.Key);
                    installed.Add(file.Key);
                }
            }
            catch
            {
                foreach (string path in installed)
                {
                    File.Delete(path);
                }

                throw;
            }

            return installed.Count;
        }

        private static void RejectLink(string path)
        {
            try
            {
                if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                {
                    throw new IOException("The import path contains a symbolic link: " + path);
                }
            }
            catch (FileNotFoundException)
            {
                // A new file will be created here.
            }
            catch (DirectoryNotFoundException)
            {
                // A new directory will be created here.
            }
        }

        private static bool SameContents(string staged, string existing)
        {
            byte[] expected = File.ReadAllBytes(staged);
            using (var reader = new BinaryReader(File.OpenRead(existing)))
            {
                if (reader.BaseStream.Length != expected.Length)
                {
                    return false;
                }

                foreach (byte value in expected)
                {
                    if (reader.ReadByte() != value)
                    {
                        return false;
                    }
                }

                return true;
            }
        }
    }
}
