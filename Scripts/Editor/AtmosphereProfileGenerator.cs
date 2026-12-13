#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Linq;
using SilentHillPort.Core;
using SilentHillPort.Unity;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace SilentHillPort.Editor
{
    public static class AtmosphereProfileGenerator
    {
        private const string DirectoryPath = "Assets/SilentHill/Resources/SilentHillPostProcessing";

        [MenuItem("Silent Hill/Generate Post-Processing Profiles")]
        public static void Generate()
        {
            GenerateProfiles(false);
        }

        [MenuItem("Silent Hill/Regenerate Default Post-Processing Profiles")]
        public static void RegenerateDefaults()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorUtility.DisplayDialog("Silent Hill", "Exit Play Mode before resetting profiles.", "OK");
                return;
            }

            bool confirmed = EditorUtility.DisplayDialog(
                "Reset built-in post-processing effects?",
                "This replaces settings for the generated effects in the six built-in world profiles and Combat. " +
                "Back up customized profiles first. Asset references, additional custom effects, custom profiles and INI overrides are preserved.",
                "Reset built-in effects", "Cancel");
            if (confirmed)
            {
                GenerateProfiles(true);
            }
        }

        private static void GenerateProfiles(bool reset)
        {
            try
            {
                if (EditorApplication.isPlayingOrWillChangePlaymode)
                {
                    throw new InvalidOperationException("Exit Play Mode before generating profiles.");
                }
                if (AtmosphereStackFactory.TypeOf("PostProcessProfile") == null)
                {
                    throw new InvalidOperationException("Install Post Processing (com.unity.postprocessing) using Package Manager first.");
                }

                Directory.CreateDirectory(DirectoryPath);
                AssetDatabase.Refresh();
                string destination = DirectoryPath + "/PostProcessResources.asset";
                if (AssetDatabase.LoadMainAssetAtPath(destination) == null)
                {
                    var type = AtmosphereStackFactory.TypeOf("PostProcessResources");
                    string source = AssetDatabase.GetAllAssetPaths().FirstOrDefault(p =>
                        p.StartsWith("Packages/com.unity.postprocessing/") &&
                        p.EndsWith(".asset") && AssetDatabase.GetMainAssetTypeAtPath(p) == type);
                    if (source == null || !AssetDatabase.CopyAsset(source, destination))
                    {
                        throw new InvalidOperationException("PostProcessResources asset was not found in the installed package.");
                    }
                }

                var catalog = new AtmosphereCatalog();
                foreach (bool other in new[] { false, true })
                {
                    foreach (var preset in catalog.World(other).Skip(1))
                    {
                        string prefix = other ? "Otherworld." : "NormalWorld.";
                        Write(DirectoryPath + "/" + prefix + preset.Id + ".asset", preset, false, reset);
                    }
                }
                Write(DirectoryPath + "/Combat.asset", new AtmospherePreset("Combat", "Combat"), true, reset);
                AssetDatabase.SaveAssets();
                AssetDatabase.Refresh();
                EditorUtility.DisplayDialog("Silent Hill", reset
                    ? "Built-in effects reset to the current defaults. Custom profiles and INI overrides were preserved."
                    : "Native post-processing profiles are ready. Existing profiles were preserved.", "OK");
            }
            catch (Exception ex)
            {
                Debug.LogException(ex);
                EditorUtility.DisplayDialog("Silent Hill", ex.Message, "OK");
            }
        }

        private static void Write(string path, AtmospherePreset preset, bool combat, bool reset)
        {
            Object existing = AssetDatabase.LoadMainAssetAtPath(path);
            if (existing != null && !reset)
            {
                return;
            }
            if (existing != null && existing.GetType() != AtmosphereStackFactory.TypeOf("PostProcessProfile"))
            {
                throw new InvalidOperationException("Not a post-processing profile: " + path);
            }

            var profile = AtmosphereStackFactory.CreateProfile(preset, combat);
            if (existing == null)
            {
                profile.name = preset.Name;
                AssetDatabase.CreateAsset(profile, path);
                foreach (Object setting in AtmosphereStackFactory.Settings(profile))
                {
                    AssetDatabase.AddObjectToAsset(setting, profile);
                }
                EditorUtility.SetDirty(profile);
                return;
            }

            // Keep the existing main asset and matching effect sub-assets in place
            // so their GUIDs and local file IDs do not change during a reset.
            var target = (ScriptableObject)existing;
            var settings = (IList)AtmosphereStackFactory.Settings(target);
            var defaults = (IList)AtmosphereStackFactory.Settings(profile);
            foreach (Object effect in defaults.Cast<Object>().ToArray())
            {
                Object previous = settings.Cast<Object>().FirstOrDefault(s => s != null && s.GetType() == effect.GetType());
                if (previous != null && AssetDatabase.GetAssetPath(previous) == path)
                {
                    EditorUtility.CopySerialized(effect, previous);
                    EditorUtility.SetDirty(previous);
                    Object.DestroyImmediate(effect);
                }
                else
                {
                    // Never modify an effect owned by another profile.
                    int index = previous == null ? -1 : settings.IndexOf(previous);
                    AssetDatabase.AddObjectToAsset(effect, target);
                    if (index < 0)
                    {
                        settings.Add(effect);
                    }
                    else
                    {
                        settings[index] = effect;
                    }
                    EditorUtility.SetDirty(effect);
                }
            }
            defaults.Clear();
            Object.DestroyImmediate(profile);
            EditorUtility.SetDirty(target);
        }
    }
}
#endif
