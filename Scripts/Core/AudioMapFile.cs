using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace SilentHillPort.Core
{
    public sealed class AudioMapEntry
    {
        public string Hook { get; set; }
        public string Files { get; set; }
        public float Volume { get; set; } = 1f;
        internal int Line;
        public bool ImplicitFile { get; internal set; }
    }

    public sealed class AudioMapFile
    {
        private readonly List<string> lines;
        public readonly List<AudioMapEntry> Entries = new List<AudioMapEntry>();
        private AudioMapFile(List<string> lines, Action<string> log)
        {
            this.lines = lines;
            for (int i = 0; i < lines.Count; i++)
            {
                string raw = lines[i].Trim();
                if (raw.Length == 0 || raw.StartsWith("#") || raw.StartsWith(";")) continue;
                var parts = raw.Split(new[] { '=' }, 3);
                if (parts.Length < 2 || parts[0].Trim().Length == 0) continue;
                float volume = 1f;
                if (parts.Length == 3 && (!float.TryParse(parts[2].Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out volume) || float.IsNaN(volume) || float.IsInfinity(volume)))
                {
                    volume = 1f;
                    log?.Invoke("AUDIO invalid volume: " + raw);
                }
                Entries.Add(new AudioMapEntry { Hook = parts[0].Trim(), Files = parts[1].Trim(), Volume = Math.Max(0f, Math.Min(1f, volume)), Line = i });
            }
        }

        public static AudioMapFile Load(string path, Action<string> log = null)
        {
            return new AudioMapFile(File.Exists(path) ? File.ReadAllLines(path).ToList() : new List<string>(), log);
        }

        // Directly named samples are valid even without an explicit INI mapping.
        // Expose known hook filenames in the mixer; write explicit entries only when edited.
        public void IncludeDirectSamples(string path, IEnumerable<string> knownHooks)
        {
            string directory = Path.GetDirectoryName(path);
            if (!Directory.Exists(directory)) return;
            var known = new HashSet<string>(knownHooks, StringComparer.Ordinal);
            var last = Entries.GroupBy(e => e.Hook, StringComparer.Ordinal).ToDictionary(g => g.Key, g => g.Last(), StringComparer.Ordinal);
            foreach (var group in Directory.GetFiles(directory).Where(f => AudioMappingDatabase.SafePath(Path.GetFileName(f)))
                .GroupBy(Path.GetFileNameWithoutExtension))
            {
                string hook = group.Key;
                if (!known.Contains(hook) && !last.ContainsKey(hook) && !AudioHookRegistry.IsRecognizedDirectHook(hook)) continue;
                if (last.TryGetValue(hook, out var existing) && !string.IsNullOrWhiteSpace(existing.Files)) continue;
                string file = group.OrderBy(f => Array.IndexOf(new[] { ".ogg", ".wav", ".mp3" }, Path.GetExtension(f).ToLowerInvariant())).First();
                // Exact filename fallback prefers OGG, then WAV, then MP3; retain that behavior.
                Entries.Add(new AudioMapEntry { Hook = hook, Files = Path.GetFileName(file), Volume = 1f, ImplicitFile = true, Line = -1 });
            }
        }

        public void SaveVolumes(string path, IEnumerable<AudioMapEntry> changed)
        {
            // Re-read to avoid overwriting unrelated external edits while the menu was open.
            var current = Load(path);
            foreach (var entry in changed)
            {
                var target = current.Entries.LastOrDefault(e => e.Hook == entry.Hook);
                string line = entry.Hook + " = " + entry.Files + " = " + Math.Max(0f, Math.Min(1f, entry.Volume)).ToString("0.######", CultureInfo.InvariantCulture);
                if (entry.ImplicitFile && (target == null || string.IsNullOrWhiteSpace(target.Files)))
                {
                    if (target == null) current.lines.Add(line);
                    else current.lines[target.Line] = line;
                }
                else
                {
                    if (target == null || target.Files != entry.Files) throw new IOException("Mapping changed on disk: " + entry.Hook);
                    current.lines[target.Line] = line;
                }
            }
            Write(path, current.lines);
        }

        public static int CreateMissing(string path, IEnumerable<string> hooks)
        {
            if (File.Exists(path)) return 0;
            var keys = hooks.Where(h => !string.IsNullOrWhiteSpace(h)).Distinct(StringComparer.Ordinal)
                .OrderBy(h => h, StringComparer.Ordinal).ToArray();
            var content = new List<string>
            {
                "# Silent Hill Orphan audio replacements",
                "# hook = filename = volume (optional 0..1; default 1)",
                "# Blank filename = continue fallback. Comma-separated files share one volume.",
                "# Generic hooks only; see AUDIO_HOOK_CATALOG.md for exact hooks."
            };
            foreach (var category in keys.GroupBy(h => h.Split('.')[0]))
            {
                content.Add("");
                content.Add("# " + category.Key);
                content.AddRange(category.Select(h => h + " ="));
            }
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, content);
                // Move without overwrite. If another process created the map,
                // preserve that file rather than replacing it with a template.
                try { File.Move(temp, path); }
                catch (IOException) when (File.Exists(path)) { return 0; }
                return keys.Length;
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }

        public static int AppendMissing(string path, IEnumerable<string> hooks)
        {
            if (!File.Exists(path)) return CreateMissing(path, hooks);
            var document = Load(path);
            var known = new HashSet<string>(document.Entries.Select(e => e.Hook), StringComparer.Ordinal);
            var missing = hooks.Where(h => !string.IsNullOrWhiteSpace(h) && known.Add(h)).OrderBy(h => h, StringComparer.Ordinal).ToArray();
            if (missing.Length == 0) return 0;
            if (document.lines.Count == 0)
            {
                document.lines.Add("# Silent Hill Orphan audio replacements");
                document.lines.Add("# hook = filename = volume (optional 0..1; default 1)");
                document.lines.Add("# Blank filename = continue fallback. Comma-separated files share one volume.");
            }
            document.lines.Add("");
            document.lines.Add("# Available hook slots (unassigned)");
            foreach (var category in missing.GroupBy(h => h.Split('.')[0]))
            {
                document.lines.Add("# " + category.Key);
                document.lines.AddRange(category.Select(h => h + " ="));
            }
            Write(path, document.lines);
            return missing.Length;
        }

        private static void Write(string path, IEnumerable<string> content)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllLines(temp, content);
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
    }

    public sealed class AudioSampleCandidate
    {
        public string Path { get; }
        public float Volume { get; }
        public AudioSampleCandidate(string path, float volume)
        {
            Path = path;
            Volume = volume;
        }
    }
}
