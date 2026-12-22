using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace SilentHillPort.Core
{
    public static class StringOverrides
    {
        public const string FileName = "string_overrides.ini";

        public static string Relative(string folder, string language = null)
        {
            return Path.Combine(folder, "localization", language == null ? FileName : "string_overrides_" + language + ".ini");
        }

        public static Dictionary<int, string> Load(string root, string folder, string language, int count,
            Action<string> warning = null, string defaultsRoot = null, bool gamepad = false)
        {
            var result = new Dictionary<int, string>();
            foreach (string directory in ResourceResolver.OverrideRoots(root))
            {
                if (gamepad && !string.IsNullOrEmpty(language))
                    Read(Path.Combine(directory, Relative(folder, language + "_gamepad")), count, result, warning);
                if (gamepad) Read(Path.Combine(directory, Relative(folder, "gamepad")), count, result, warning);
                if (!string.IsNullOrEmpty(language))
                    Read(Path.Combine(directory, Relative(folder, language)), count, result, warning);
                Read(Path.Combine(directory, Relative(folder)), count, result, warning);
            }
            // Bundled PC tutorial defaults are not user overrides. Keep them
            // below every enabled mod and loose override, even an empty value.
            // They remain available when optional resource overrides are disabled.
            if (!string.IsNullOrEmpty(defaultsRoot))
            {
                if (gamepad && !string.IsNullOrEmpty(language))
                    Read(Path.Combine(defaultsRoot, Relative(folder, language + "_gamepad")), count, result, warning);
                if (gamepad) Read(Path.Combine(defaultsRoot, Relative(folder, "gamepad")), count, result, warning);
                if (!string.IsNullOrEmpty(language))
                    Read(Path.Combine(defaultsRoot, Relative(folder, language)), count, result, warning);
                Read(Path.Combine(defaultsRoot, Relative(folder)), count, result, warning);
            }
            return result;
        }

        private static void Read(string path, int count, Dictionary<int, string> result, Action<string> warning)
        {
            if (!File.Exists(path)) return;
            try
            {
                var local = new Dictionary<int, string>();
                int lineNumber = 0;
                foreach (string line in File.ReadLines(path, new UTF8Encoding(false, true)))
                {
                    lineNumber++;
                    string trimmed = line.TrimStart();
                    if (trimmed.Length == 0 || trimmed.StartsWith("#") || trimmed.StartsWith(";")) continue;
                    int equals = line.IndexOf('=');
                    string key = equals < 0 ? "" : line.Substring(0, equals).Trim();
                    if (key.Length != 3 || !int.TryParse(key, NumberStyles.None, CultureInfo.InvariantCulture, out int index) || index < 0 || index >= count)
                    {
                        warning?.Invoke(path + ":" + lineNumber + ": invalid localization identifier");
                        continue;
                    }
                    string value = line.Substring(equals + 1);
                    if (value.StartsWith(" ")) value = value.Substring(1);
                    local[index] = Unescape(value);
                }
                foreach (var entry in local)
                    if (!result.ContainsKey(entry.Key)) result.Add(entry.Key, entry.Value);
            }
            catch (Exception ex)
            {
                warning?.Invoke("String overrides: " + path + ": " + ex.Message);
            }
        }

        private static string Unescape(string value)
        {
            var text = new StringBuilder();
            for (int i = 0; i < value.Length; i++)
            {
                if (value[i] == '\\' && i + 1 < value.Length)
                {
                    char next = value[i + 1];
                    if (next == 'n' || next == 'r' || next == '\\')
                    {
                        text.Append(next == 'n' ? '\n' : next == 'r' ? '\r' : '\\');
                        i++;
                        continue;
                    }
                }
                text.Append(value[i]);
            }
            return text.ToString();
        }

        public static int CreateMissing(string path)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                using (File.Open(path, FileMode.CreateNew, FileAccess.Write)) { }
                return 1;
            }
            catch (IOException) when (File.Exists(path))
            {
                return 0;
            }
        }
    }
}
