using System;
using System.IO;
using System.Collections.Generic;

namespace SilentHillPort.Core
{
    public sealed class AudioMappingDatabase
    {
        private readonly string root;
        private readonly string resourceFolder;
        private readonly Dictionary<string, Dictionary<string, List<AudioSampleCandidate>>> layers = new Dictionary<string, Dictionary<string, List<AudioSampleCandidate>>>(StringComparer.Ordinal);
        private readonly Random random = new Random();
        private readonly string[][] titleLayers, sharedLayers, originalLayers;
        private static readonly string[] Extensions = { "ogg", "wav", "mp3" };

        public AudioMappingDatabase(string root, Action<string> log, GameRuntimeBase profile = null)
            : this(root, log, (profile ?? new Orphan1GameRuntime()).ResourceFolder)
        {
        }

        public AudioMappingDatabase(string root, Action<string> log, string resourceFolder)
        {
            this.root = root;
            this.resourceFolder = resourceFolder;
            titleLayers = new List<string[]>(TitleDirectories()).ToArray();
            sharedLayers = new List<string[]>(SharedDirectories()).ToArray();
            originalLayers = new List<string[]>(OriginalDirectories()).ToArray();
            foreach (string directory in AllMappingDirectories())
            {
                var entries = new Dictionary<string, List<AudioSampleCandidate>>(StringComparer.Ordinal);
                layers[directory] = entries;
                string file = Path.Combine(directory, "audio_map.ini");
                if (!File.Exists(file))
                    continue;

                try
                {
                    foreach (var entry in AudioMapFile.Load(file, log).Entries)
                    {
                        string hook = entry.Hook;
                        if (hook.Contains("*") || hook.Contains("?")) continue;
                        if (string.IsNullOrWhiteSpace(entry.Files))
                        {
                            entries.Remove(hook);
                            continue;
                        }
                        var paths = new List<AudioSampleCandidate>();
                        foreach (string value in entry.Files.Split(','))
                        {
                            string relative = value.Trim().Replace('\\', '/');
                            if (!SafePath(relative))
                            {
                                log?.Invoke("AUDIO invalid mapping candidate: " + value);
                                continue;
                            }
                            string path = Path.GetFullPath(Path.Combine(directory, relative));
                            if (!paths.Exists(candidate => candidate.Path == path))
                                paths.Add(new AudioSampleCandidate(path, entry.Volume));
                        }
                        if (paths.Count > 0) entries[hook] = paths;
                    }
                }
                catch (Exception ex)
                {
                    log?.Invoke("AUDIO mapping read failed: " + file + " " + ex.Message);
                }
            }
        }

        public static bool SafePath(string path)
        {
            if (string.IsNullOrWhiteSpace(path) || Path.IsPathRooted(path) || path.Contains(":"))
                return false;
            foreach (string part in path.Split('/'))
                if (part == ".." || part == "." || part.Length == 0 || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                    return false;
            return Array.IndexOf(Extensions, Path.GetExtension(path).TrimStart('.').ToLowerInvariant()) >= 0;
        }

        // Title overrides win over shared overrides even if a shared file is
        // a more specific hook. Original extracted samples are the last tier.
        // Keep legacy sampled MIDI-directory replacements within their title tier.
        private IEnumerable<string[]> TitleDirectories()
        {
            foreach (string directory in ResourceResolver.OverrideRoots(root))
            {
                yield return new[] { Path.Combine(directory, Path.Combine(resourceFolder, "audio")),
                    Path.Combine(directory, Path.Combine(resourceFolder, resourceFolder == "sh3" ? "volumes/01" : "sfx/mid")) };
            }
        }

        private IEnumerable<string[]> SharedDirectories()
        {
            foreach (string directory in ResourceResolver.OverrideRoots(root))
            {
                yield return new[] { Path.Combine(directory, "shared", "audio"),
                    Path.Combine(directory, "shared") };
            }
        }

        private IEnumerable<string[]> OriginalDirectories()
        {
            yield return new[] { Path.Combine(root, Path.Combine(resourceFolder, "audio")),
                Path.Combine(root, Path.Combine(resourceFolder, resourceFolder == "sh3" ? "volumes/01" : "sfx/mid")) };
        }

        private IEnumerable<string> AllMappingDirectories()
        {
            foreach (var tier in new[] { titleLayers, sharedLayers, originalLayers })
                foreach (var package in tier)
                    foreach (string dir in package) yield return dir;
        }

        private IEnumerable<AudioSampleCandidate> InDirectory(string directory, string hook)
        {
            if (layers.TryGetValue(directory, out var entries) && entries.TryGetValue(hook, out var mapped))
            {
                // Shuffle a copy so every request gets a fresh random order.
                var shuffled = new List<AudioSampleCandidate>(mapped);
                for (int i = shuffled.Count - 1; i > 0; i--)
                {
                    int j = random.Next(i + 1);
                    var temporary = shuffled[i];
                    shuffled[i] = shuffled[j];
                    shuffled[j] = temporary;
                }
                foreach (var candidate in shuffled) yield return candidate;
            }
            foreach (string extension in Extensions)
                yield return new AudioSampleCandidate(Path.GetFullPath(Path.Combine(directory, hook + "." + extension)), 1f);
        }

        public IEnumerable<string> Candidates(string hook) => Candidates(new[] { hook });

        public IEnumerable<string> Candidates(IEnumerable<string> hooks)
        {
            foreach (var candidate in SampleCandidates(hooks)) yield return candidate.Path;
        }

        public IEnumerable<AudioSampleCandidate> SampleCandidates(IEnumerable<string> hooks)
        {
            var valid = new List<string>();
            foreach (string hook in hooks)
                if (!string.IsNullOrWhiteSpace(hook) && Path.GetFileName(hook) == hook &&
                    !hook.Contains(":") && !hook.Contains("\\") && !hook.Contains("/") &&
                    hook != "." && hook != ".." && !valid.Contains(hook)) valid.Add(hook);

            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (var tier in ResourceResolver.Enabled
                ? new[] { titleLayers, sharedLayers, originalLayers }
                : new[] { originalLayers })
                foreach (var package in tier)
                    foreach (string hook in valid)
                        foreach (string directory in package)
                            foreach (var candidate in InDirectory(directory, hook))
                                if (seen.Add(candidate.Path)) yield return candidate;
        }
    }
}
