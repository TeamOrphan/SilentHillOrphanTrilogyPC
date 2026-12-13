using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SilentHillPort.Core
{
    public sealed class AtmospherePreset
    {
        public string Id { get; }
        public string Name { get; set; }
        public bool Overridden { get; internal set; }
        public float Temperature, Tint, Saturation, Contrast, Exposure, Vignette, FilmGrain, Bloom, ChromaticAberration, LensDistortion;
        public bool PreserveReds;
        public bool OverrideTonemapper = true;
        public float RedSaturation = 1f;
        public float RedHueWidth = 20f;
        public float RedMinSaturation = .45f;

        public AtmospherePreset(string id, string name, float temperature = 0, float tint = 0,
            float saturation = 0, float contrast = 0, float exposure = 0, float vignette = 0,
            float grain = 0, float bloom = 0, float aberration = 0, float distortion = 0)
        {
            Id = id;
            Name = name;
            Temperature = temperature;
            Tint = tint;
            Saturation = saturation;
            Contrast = contrast;
            Exposure = exposure;
            Vignette = vignette;
            FilmGrain = grain;
            Bloom = bloom;
            ChromaticAberration = aberration;
            LensDistortion = distortion;
        }
    }

    // Pure-data catalog: independent Normal/Otherworld presets and a combat layer.
    // Existing assets can be tuned in Unity; external config overrides individual
    // fields and can introduce additional named profiles without asset bundles.
    public sealed class AtmosphereCatalog
    {
        public readonly List<AtmospherePreset> Normal = new List<AtmospherePreset>();
        public readonly List<AtmospherePreset> Otherworld = new List<AtmospherePreset>();
        public float CombatGrain = .40f;
        public float FadeIn = .25f;
        public float FadeOut = .50f;
        public const string RelativePath = "display/post_processing.ini";

        public AtmosphereCatalog()
        {
            Normal.Add(new AtmospherePreset("Original", "Original"));
            Normal.Add(new AtmospherePreset("ColdAtmosphere", "Cold Atmosphere", -30, 0, -30, -60, 2f, .12f, .05f, .05f));
            Normal.Add(new AtmospherePreset("Desolation", "Desolation", -50, 0, -65, -50, 2.2f, .20f, .12f, .05f));
            Normal.Add(new AtmospherePreset("Bleak", "Bleak", -10, 0, -90, -40, 2.5f, .30f, .22f, .10f));
            // Preserve the narrow saturated-red range in Normal World only.
            for (int i = 1; i < Normal.Count; i++)
            {
                Normal[i].PreserveReds = true;
                Normal[i].OverrideTonemapper = false;
                Normal[i].RedSaturation = 1f + (i - 1) * .10f;
            }
            Otherworld.Add(new AtmospherePreset("Original", "Original"));
            Otherworld.Add(new AtmospherePreset("Corruption", "Corruption", 15, 5, -10, 0, .5f, .20f, .12f, .10f, .08f));
            Otherworld.Add(new AtmospherePreset("Decay", "Decay", 25, -65, -30, -5, -.15f, .35f, .25f, .15f, .15f));
            // Lens distortion is kept at zero initially: shifted pixels must not
            // diverge from native interaction/weak-point hit rectangles.
            Otherworld.Add(new AtmospherePreset("Nightmare", "Nightmare", 40, 25, -20, 0, 0, .48f, .40f, .30f, .30f));
        }

        public List<AtmospherePreset> World(bool other) => other ? Otherworld : Normal;
        public AtmospherePreset Find(bool other, string id) => World(other).FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? World(other)[0];

        public static AtmosphereCatalog Load(string root, string folder, Action<string> warning = null)
        {
            var result = new AtmosphereCatalog();
            foreach (string directory in ResourceResolver.OverrideRoots(root).Reverse())
            {
                result.Read(Path.Combine(directory, "shared", RelativePath), warning);
                result.Read(Path.Combine(directory, folder, RelativePath), warning);
            }
            return result;
        }

        private void Read(string path, Action<string> warning)
        {
            if (!File.Exists(path)) return;
            try
            {
                string section = "";
                int lineNumber = 0;
                foreach (string raw in File.ReadLines(path))
                {
                    lineNumber++;
                    string line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#") || line.StartsWith(";")) continue;
                    if (line.StartsWith("[") && line.EndsWith("]"))
                    {
                        section = line.Substring(1, line.Length - 2).Trim();
                        continue;
                    }
                    int equals = line.IndexOf('=');
                    if (equals <= 0) { warning?.Invoke(path + ":" + lineNumber + ": invalid setting"); continue; }
                    string key = line.Substring(0, equals).Trim().ToLowerInvariant();
                    string value = line.Substring(equals + 1).Trim();
                    if (string.Equals(section, "Combat", StringComparison.OrdinalIgnoreCase))
                    {
                        if (!TryNumber(value, out float n)) continue;
                        if (key == "filmgrain") CombatGrain = Clamp(n, 0, 1);
                        else if (key == "fadein") FadeIn = Clamp(n, .01f, 10);
                        else if (key == "fadeout") FadeOut = Clamp(n, .01f, 10);
                        continue;
                    }
                    int dot = section.IndexOf('.');
                    if (dot <= 0) continue;
                    string world = section.Substring(0, dot);
                    string id = section.Substring(dot + 1);
                    if (id.Length == 0 || id.Length > 64 || !id.All(c => char.IsLetterOrDigit(c) || c == '_' || c == '-') || string.Equals(id, "Original", StringComparison.OrdinalIgnoreCase)) continue;
                    List<AtmospherePreset> list;
                    if (string.Equals(world, "NormalWorld", StringComparison.OrdinalIgnoreCase)) list = Normal;
                    else if (string.Equals(world, "Otherworld", StringComparison.OrdinalIgnoreCase)) list = Otherworld;
                    else continue;
                    var preset = list.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase));
                    if (preset == null) { preset = new AtmospherePreset(id, id); list.Add(preset); }
                    if (key == "name") { if (value.Length > 0) preset.Name = value; continue; }
                    if (key == "preservereds")
                    {
                        if (bool.TryParse(value, out bool preserve)) preset.PreserveReds = preserve;
                        else if (value == "1" || value == "0") preset.PreserveReds = value == "1";
                        else warning?.Invoke(path + ":" + lineNumber + ": invalid PreserveReds boolean");
                        continue;
                    }
                    if (!TryNumber(value, out float v)) { warning?.Invoke(path + ":" + lineNumber + ": invalid number"); continue; }
                    // Red restoration is a separate compositing pass; changing
                    // these settings must not discard an edited native profile.
                    if (key == "redsaturation") { preset.RedSaturation = Clamp(v, 0, 2); continue; }
                    if (key == "redhuewidth") { preset.RedHueWidth = Clamp(v, 1, 45); continue; }
                    if (key == "redminsaturation") { preset.RedMinSaturation = Clamp(v, 0, 1); continue; }
                    switch (key)
                    {
                        case "temperature": preset.Temperature = Clamp(v, -100, 100); break;
                        case "tint": preset.Tint = Clamp(v, -100, 100); break;
                        case "saturation": preset.Saturation = Clamp(v, -100, 100); break;
                        case "contrast": preset.Contrast = Clamp(v, -100, 100); break;
                        case "exposure": preset.Exposure = Clamp(v, -3, 3); break;
                        case "vignette": preset.Vignette = Clamp(v, 0, 1); break;
                        case "filmgrain": preset.FilmGrain = Clamp(v, 0, 1); break;
                        case "bloom": preset.Bloom = Clamp(v, 0, 2); break;
                        case "chromaticaberration": preset.ChromaticAberration = Clamp(v, 0, 1); break;
                        // Geometric distortion is intentionally not exposed until
                        // inverse hit-testing can be implemented for it.
                        default: continue;
                    }
                    preset.Overridden = true;
                }
            }
            catch (Exception ex) { warning?.Invoke("Post-processing: " + path + ": " + ex.Message); }
        }

        private static float Clamp(float n, float min, float max) => Math.Max(min, Math.Min(max, n));
        private static bool TryNumber(string value, out float n) => float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out n) && !float.IsNaN(n) && !float.IsInfinity(n);

        public static int CreateMissing(string path, bool shared)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            try
            {
                using (var stream = File.Open(path, FileMode.CreateNew, FileAccess.Write))
                using (var writer = new StreamWriter(stream, new UTF8Encoding(false)))
                {
                    if (shared)
                    {
                        // Commented documentation: Unity profile assets remain
                        // authoritative until a modder explicitly sets a value.
                        writer.WriteLine("# Optional named post-processing overrides; uncomment entries to customize.");
                        writer.WriteLine("# Original is always unprocessed; geometry-changing effects are disabled.");
                        writer.WriteLine("# Name, Temperature, Tint, Saturation, Contrast, Exposure, Vignette, FilmGrain, Bloom, ChromaticAberration");
                        var catalog = new AtmosphereCatalog();
                        foreach (bool other in new[] { false, true })
                        foreach (var preset in catalog.World(other).Skip(1))
                        {
                            writer.WriteLine();
                            writer.WriteLine("# [" + (other ? "Otherworld." : "NormalWorld.") + preset.Id + "]");
                            writer.WriteLine("# Name = " + preset.Name);
                            if (!other)
                            {
                                writer.WriteLine("# PreserveReds = " + (preset.PreserveReds ? "true" : "false"));
                                writer.WriteLine("# RedSaturation = " + preset.RedSaturation.ToString(CultureInfo.InvariantCulture));
                                writer.WriteLine("# RedHueWidth = " + preset.RedHueWidth.ToString(CultureInfo.InvariantCulture));
                                writer.WriteLine("# RedMinSaturation = " + preset.RedMinSaturation.ToString(CultureInfo.InvariantCulture));
                            }
                            foreach (var field in new[] { "Temperature", "Tint", "Saturation", "Contrast", "Exposure", "Vignette", "FilmGrain", "Bloom", "ChromaticAberration" })
                                writer.WriteLine("# " + field + " = " + ((float)typeof(AtmospherePreset).GetField(field).GetValue(preset)).ToString(CultureInfo.InvariantCulture));
                        }
                        writer.WriteLine("\n# [Combat]\n# FilmGrain = 0.40\n# FadeIn = 0.25\n# FadeOut = 0.50");
                    }
                }
                return 1;
            }
            catch (IOException) when (File.Exists(path)) { return 0; }
        }
    }
}
