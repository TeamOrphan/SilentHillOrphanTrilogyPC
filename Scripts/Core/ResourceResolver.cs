using System;
using System.IO;
using System.Collections.Generic;

namespace SilentHillPort.Core
{
    public static class ResourceResolver
    {
        public static bool Enabled = true;
        // Session graphics preference; leave scripts, localization and mods alone.
        public static bool GraphicsOverridesEnabled = true;

        private static bool SafeRelative(string relative)
        {
            return !string.IsNullOrWhiteSpace(relative) && !Path.IsPathRooted(relative) &&
                !relative.Contains(":") && !Array.Exists(relative.Split('/', '\\'), x => x == ".." || x == ".");
        }

        // Sessions configure an explicit snapshot before loading any resource.
        // Unconfigured standalone tools retain the legacy directory ordering.
        private static readonly Dictionary<string, string[]> ModOrders = new Dictionary<string, string[]>(StringComparer.Ordinal);

        public static void SetModOrder(string root, IEnumerable<string> enabledIds)
        {
            string key = Path.GetFullPath(root);
            string mods = Path.Combine(Directory.GetParent(key).FullName, "Mods");
            var ordered = new List<string>();
            foreach (string id in enabledIds)
            {
                if (!ModCatalog.SafeId(id)) continue;
                string path = Path.Combine(mods, id);
                if (!ordered.Contains(path)) ordered.Add(path);
            }
            ModOrders[key] = ordered.ToArray();
        }

        public static void ClearModOrder(string root) => ModOrders.Remove(Path.GetFullPath(root));

        // Explicit enabled mod order, then loose Overrides.
        public static IEnumerable<string> OverrideRoots(string root)
        {
            if (!Enabled) yield break;
            string parent = Directory.GetParent(Path.GetFullPath(root)).FullName;
            string mods = Path.Combine(parent, "Mods");
            if (ModOrders.TryGetValue(Path.GetFullPath(root), out var ordered))
            {
                foreach (string directory in ordered)
                    if (Directory.Exists(directory)) yield return directory;
            }
            else if (Directory.Exists(mods))
            {
                string[] dirs = Directory.GetDirectories(mods);
                Array.Sort(dirs, StringComparer.Ordinal);
                for (int i = dirs.Length - 1; i >= 0; i--)
                    yield return dirs[i];
            }
            yield return Path.Combine(parent, "Overrides");
        }

        public static IEnumerable<string> OverrideCandidates(string root, string relative)
        {
            if (!SafeRelative(relative)) yield break;
            foreach (string directory in OverrideRoots(root))
                yield return Path.Combine(directory, relative);
        }

        // Raw IDs are title-specific. Never implicitly search shared for these.
        public static IEnumerable<string> Candidates(string root, string relative)
        {
            if (!SafeRelative(relative)) yield break;
            bool graphic = relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(relative), "palettes.bin", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFileName(relative), "palettes.pdt", StringComparison.OrdinalIgnoreCase);
            if (GraphicsOverridesEnabled || !graphic)
                foreach (string path in OverrideCandidates(root, relative)) yield return path;
            yield return Path.Combine(root, relative);
        }

        public static string Resolve(string root, string relative)
        {
            foreach (string path in Candidates(root, relative))
                if (File.Exists(path)) return path;
            if (!SafeRelative(relative)) throw new ArgumentException("Invalid resource path", nameof(relative));
            return Path.Combine(root, relative);
        }

        public static string ReplacePath(string root, string original) => Resolve(root, Path.GetRelativePath(root, original));
    }
}
