using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using SilentHillPort.Core;

namespace SilentHillPort.Orphan3
{
    public sealed class Orphan3ResourceDatabase
    {
        private readonly string root;
        private readonly Dictionary<int, string> paths = new Dictionary<int, string>();
        public int Count => paths.Count;
        public IEnumerable<int> Ids(string extension) => paths.Where(p => p.Value.EndsWith("." + extension, StringComparison.Ordinal)).Select(p => p.Key).OrderBy(id => id);
        public Orphan3ResourceDatabase(string gameDataRoot)
        {
            root = gameDataRoot;
            ReadVolume(1, "b.mbf", 577);
            ReadVolume(2, "p.mbf", 427);
        }

        private void ReadVolume(int volume, string name, int expectedCount)
        {
            byte[] bytes = File.ReadAllBytes(Path.Combine(root, "sh3", "raw", name));
            var input = new Orphan3Binary(bytes);
            int size = input.Length32();
            int boundary = input.Length32();
            int count = input.Length32();
            if (size != bytes.Length - 4 || count != expectedCount || boundary != 4 + 8 * count)
                throw new InvalidDataException("Invalid MBF header: " + name);
            int payload = boundary + 12;
            if (payload > bytes.Length || new Orphan3Binary(bytes, payload - 4).Length32() != bytes.Length - payload)
                throw new InvalidDataException("Invalid MBF payload: " + name);
            int cursor = 0;
            for (int slot = 0; slot < count; slot++)
            {
                int length = input.Length32();
                int offset = input.Length32();
                if (offset != cursor || length > bytes.Length - payload - cursor)
                    throw new InvalidDataException("Invalid MBF span: " + name + " #" + slot);
                int id = (volume << 24) | slot;
                int at = payload + cursor;
                string extension = length == 0 ? "empty" :
                    Starts(bytes, at, length, new byte[] {137,80,78,71,13,10,26,10}) ? "png" :
                    Starts(bytes, at, length, new byte[] {77,84,104,100}) ? "mid" : "bin";
                string relative = $"sh3/volumes/{volume:x2}/{id:x8}.{extension}";
                string original = Path.Combine(root, relative);
                if (!File.Exists(original) || new FileInfo(original).Length != length)
                    throw new InvalidDataException("Missing or truncated original slot: " + relative);
                paths.Add(id, relative);
                cursor += length;
            }
            if (cursor != bytes.Length - payload) throw new InvalidDataException("MBF trailing data: " + name);
        }

        private static bool Starts(byte[] data, int at, int length, byte[] signature)
        {
            if (length < signature.Length) return false;
            for (int i = 0; i < signature.Length; i++) if (data[at + i] != signature[i]) return false;
            return true;
        }

        public byte[] Read(int id, string extension, bool allowOverrides = true)
        {
            if (!paths.TryGetValue(id, out string path) || !path.EndsWith("." + extension, StringComparison.Ordinal))
                throw new InvalidDataException($"Resource {id:x8} is not a {extension} slot.");
            return File.ReadAllBytes(allowOverrides ? ResourceResolver.Resolve(root, path) : Path.Combine(root, path));
        }
    }

    public sealed class Orphan3LocalizationDatabase
    {
        public string[] Entries { get; }
        public string Language { get; }
        private readonly string root;
        private Dictionary<int, string> overrides = new Dictionary<int, string>();
        private static readonly Dictionary<string, string> Languages = new Dictionary<string, string>
        {
            {"en", "english"}, {"fr", "french"}, {"de", "german"},
            {"it", "italian"}, {"es", "spanish"}, {"pt", "portuguese"}
        };
        public Orphan3LocalizationDatabase(string root, string language)
        {
            this.root = root;
            Language = Languages.ContainsKey(language ?? "") ? language : "en";
            string relative = "sh3/raw/TRAD_" + Languages[Language] + ".loc";
            Entries = Decode(File.ReadAllBytes(ResourceResolver.Resolve(root, relative)));
            ReloadOverrides();
        }
        public void ReloadOverrides()
        {
            Action<string> warning = message =>
            {
                try
                {
                    string dir = Path.Combine(root, "log", "sh3", "foundation");
                    Directory.CreateDirectory(dir);
                    File.AppendAllText(Path.Combine(dir, "string_overrides_warnings.txt"), message + Environment.NewLine);
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            };
            overrides = StringOverrides.Load(root, "sh3", Language, Entries.Length, warning);
            gamepadOverrides = StringOverrides.Load(root, "sh3", Language, Entries.Length, warning, null, true);
        }
        public Func<string, string> PCKeyFormatter { get; set; }
        public Func<bool> UseGamepadOverrides { get; set; }
        private Dictionary<int,string> gamepadOverrides = new Dictionary<int,string>();

        public bool TryOverride(int index, out string text)
        {
            if (!(UseGamepadOverrides?.Invoke() == true ? gamepadOverrides : overrides).TryGetValue(index, out text)) return false;
            if (PCKeyFormatter != null) text = PCKeyFormatter(text);
            return true;
        }
        public string ResolveDisplay(int index, Func<string,string> formatter)
        {
            if ((UseGamepadOverrides?.Invoke() == true ? gamepadOverrides : overrides).TryGetValue(index, out var text))
                return formatter == null ? text : formatter(text);
            return index >= 0 && index < Entries.Length ? Entries[index] : "[LOC " + index + "]";
        }
        public string Resolve(int index)
        {
            if (TryOverride(index, out string text)) return text;
            return index >= 0 && index < Entries.Length ? Entries[index] : "[LOC " + index + "]";
        }
        // The imported banks share identifiers. Find an unambiguous reference
        // entry in English, then the caller resolves the same ID in the selected
        // language. No original strings are distributed with the port.
        public int FindUniqueEnglishEntry(params string[] terms)
        {
            if (terms == null || terms.Length == 0) return -1;
            try
            {
                string[] english = Language == "en" ? Entries :
                    Decode(File.ReadAllBytes(ResourceResolver.Resolve(root,"sh3/raw/TRAD_english.loc")));
                int match = -1;
                for (int i = 0; i < english.Length; i++)
                {
                    if (!terms.All(t => english[i].IndexOf(t,StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                    if (match >= 0) return -1;
                    match = i;
                }
                return match;
            }
            catch (InvalidDataException) { return -1; }
            catch (IOException) { return -1; }
            catch (UnauthorizedAccessException) { return -1; }
        }
        public static string[] Decode(byte[] data)
        {
            var input = new Orphan3Binary(data);
            if (input.Length32() != 1866 || input.Length32() != 620) throw new InvalidDataException("Invalid LOC header.");
            input.Skip(1866);
            int start = input.Position;
            var result = new string[620];
            for (int i = 0; i < result.Length; i++)
            {
                if (i > 0 && new Orphan3Binary(data, 9 + 3 * i).U24() != input.Position - start)
                    throw new InvalidDataException("LOC offset mismatch at " + i);
                result[i] = input.Utf8(input.U16());
            }
            input.End();
            return result;
        }
        public string Csv()
        {
            var csv = new StringBuilder("index,text\r\n");
            for (int i = 0; i < Entries.Length; i++)
                csv.Append(i).Append(",\"").Append(Entries[i].Replace("\"", "\"\"")).Append("\"\r\n");
            return csv.ToString();
        }
    }
}
