using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        // Title-local assets only. Do not assume the first game's OMS sprite
        // sheet layout is compatible with the second game.
        private readonly Dictionary<string, Texture2D> sequelInteractionIcons =
            new Dictionary<string, Texture2D>(StringComparer.OrdinalIgnoreCase);

        private static readonly Dictionary<string, string[]> SequelIconNames =
            new Dictionary<string, string[]>(StringComparer.OrdinalIgnoreCase)
            {
                { "eye", new[] { "interactioneye", "menueye", "iconeye", "eye", "iconlook", "menulook" } },
                { "hand", new[] { "interactionhand", "menuhand", "iconhand", "hand", "icontouch", "menutouch" } },
                { "item", new[] { "interactionitem", "menuitem", "iconitem", "menuinventory", "iconinventory", "backpack", "rucksack" } }
            };

        private static string IconName(string path)
        {
            return new string(Path.GetFileNameWithoutExtension(path).Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
        }

        private void LoadSequelInteractionIcons(string root)
        {
            InitializeSequelOmsLayout();
            string directory = Path.Combine(root, "sh2", "gfx");
            if (!Directory.Exists(directory)) return;
            try
            {
                var paths = Directory.GetFiles(directory, "*.png", SearchOption.AllDirectories)
                    .OrderBy(path => path, StringComparer.OrdinalIgnoreCase).ToArray();
                var config = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                const string relative = "sh2/gfx/interaction_icons.ini";
                string configuration = replacementGraphics ? ResourceResolver.Resolve(root, relative) : Path.Combine(root, relative);
                if (File.Exists(configuration))
                {
                    foreach (string raw in File.ReadLines(configuration))
                    {
                        string line = raw.Trim();
                        if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                        int equals = line.IndexOf('=');
                        if (equals > 0) config[line.Substring(0, equals).Trim()] = line.Substring(equals + 1).Trim();
                    }
                }
                var report = new List<string> { "Orphan 2 interaction art — title-local paths relative to sh2/gfx", "Native OMS sheets take priority. Individual icon mappings are the fallback.", sequelOmsLayoutReport };
                foreach (var action in SequelIconNames)
                {
                    foreach (bool hover in new[] { false, true })
                    {
                        string key = action.Key + (hover ? ".hover" : "");
                        string spec;
                        if (!config.TryGetValue(key, out spec))
                        {
                            string[] names = hover ? action.Value.SelectMany(n => new[] { n + "selected", n + "hover", n + "highlight" }).ToArray() : action.Value;
                            var matching = paths.Where(path => names.Contains(IconName(path))).ToArray();
                            if (matching.Length != 1)
                            {
                                report.Add(key + ": " + (matching.Length == 0 ? "no named match" : "ambiguous: " + string.Join(", ", matching.Select(p => Path.GetRelativePath(directory, p)))));
                                continue;
                            }
                            spec = Path.GetRelativePath(directory, matching[0]);
                        }
                        var texture = ReadSequelInteractionIcon(root, spec);
                        if (texture != null)
                        {
                            sequelInteractionIcons[key] = texture;
                            report.Add(key + ": " + spec);
                        }
                        else report.Add(key + ": invalid or missing " + spec);
                    }
                }
                report.Add("\nOriginal PNG inventory (relative path, dimensions):");
                foreach (string path in paths)
                {
                    // Read PNG IHDR only. No original art is exported or bundled.
                    using (var input = File.OpenRead(path))
                    {
                        var header = new byte[24];
                        if (input.Read(header, 0, header.Length) != header.Length || header[0] != 137 || header[1] != 80) continue;
                        int w = (header[16] << 24) | (header[17] << 16) | (header[18] << 8) | header[19];
                        int h = (header[20] << 24) | (header[21] << 16) | (header[22] << 8) | header[23];
                        report.Add(Path.GetRelativePath(directory, path) + "," + w + "," + h);
                    }
                }
                new AuditLog(root, "graphics", gameRuntime).Write("interaction_icons.txt", string.Join("\n", report));
            }
            catch (Exception ex)
            {
                trace?.WriteLine("SH2 INTERACTION ART: " + ex.Message);
            }
        }

        private Texture2D ReadSequelInteractionIcon(string root, string spec)
        {
            // Optional top-left atlas rectangle, e.g. ui.png|8,12,16,16.
            string[] pieces = spec.Split('|');
            string relative = pieces[0].Trim().Replace('\\', '/');
            if (pieces.Length > 2 || !relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase) ||
                Path.IsPathRooted(relative) || relative.Contains(":") || relative.Split('/').Any(p => p == ".." || p == "." || p.Length == 0)) return null;
            string asset = "sh2/gfx/" + relative;
            IEnumerable<string> candidates = replacementGraphics ? ResourceResolver.Candidates(root, asset) : new[] { Path.Combine(root, asset) };
            foreach (string path in candidates)
            {
                if (!File.Exists(path)) continue;
                Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                try
                {
                    if (!source.LoadImage(File.ReadAllBytes(path))) continue;
                    source.filterMode = FilterMode.Point;
                    source.wrapMode = TextureWrapMode.Clamp;
                    if (pieces.Length == 1)
                    {
                        Texture2D result = source;
                        source = null;
                        return result;
                    }
                    string[] fields = pieces[1].Split(',');
                    var rect = new int[4];
                    if (fields.Length != 4 || !Enumerable.Range(0, 4).All(i => int.TryParse(fields[i], out rect[i]))) continue;
                    if (rect[0] < 0 || rect[1] < 0 || rect[2] <= 0 || rect[3] <= 0 ||
                        rect[0] > source.width - rect[2] || rect[1] > source.height - rect[3]) continue;
                    var cropped = new Texture2D(rect[2], rect[3], TextureFormat.RGBA32, false);
                    cropped.SetPixels(source.GetPixels(rect[0], source.height - rect[1] - rect[3], rect[2], rect[3]));
                    cropped.Apply();
                    cropped.filterMode = FilterMode.Point;
                    cropped.wrapMode = TextureWrapMode.Clamp;
                    return cropped;
                }
                catch (Exception ex) { trace?.WriteLine("SH2 INTERACTION ART candidate " + path + ": " + ex.Message); }
                finally { if (source != null) Destroy(source); }
            }
            return null;
        }

        private bool DrawSequelInteractionIcon(Rect rect, bool enabled, string key, string hook)
        {
            if (!sequelInteractionIcons.TryGetValue(key, out Texture2D texture)) return false;
            bool old = GUI.enabled;
            GUI.enabled = old && enabled;
            if (Hovered(rect) && sequelInteractionIcons.TryGetValue(key + ".hover", out Texture2D highlighted)) texture = highlighted;
            else texture = InterfacePalette.TextureFor(texture);
            bool clicked = ActionButton(rect, new GUIContent(texture, key), hook);
            GUI.enabled = old;
            return clicked;
        }

        private void ReleaseSequelInteractionIcons()
        {
            foreach (var texture in sequelInteractionIcons.Values) Destroy(texture);
            sequelInteractionIcons.Clear();
        }
    }
}
