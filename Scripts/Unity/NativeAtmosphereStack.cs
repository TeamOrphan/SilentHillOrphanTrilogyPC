using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using SilentHillPort.Core;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace SilentHillPort.Unity
{
    // Reflection keeps the base port buildable without an optional package.
    // These are real PostProcessProfile / PostProcessVolume assets and components.
    public static class AtmosphereStackFactory
    {
        public static Type TypeOf(string name)
        {
            foreach (var assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                var type = assembly.GetType("UnityEngine.Rendering.PostProcessing." + name);
                if (type != null) return type;
            }
            return null;
        }

        public static void Set(object target, string field, object value)
        {
            var member = target.GetType().GetField(field);
            if (member != null) member.SetValue(target, value);
            else target.GetType().GetProperty(field).SetValue(target, value, null);
        }

        private static object Get(object target, string field)
        {
            var member = target.GetType().GetField(field);
            return member != null ? member.GetValue(target) : target.GetType().GetProperty(field).GetValue(target, null);
        }

        private static void Parameter(object target, string name, object value)
        {
            object parameter = Get(target, name);
            var field = parameter.GetType().GetField("value");
            if (field.FieldType.IsEnum) value = Enum.Parse(field.FieldType, (string)value);
            field.SetValue(parameter, value);
            Set(parameter, "overrideState", true);
        }

        private static object Add(ScriptableObject profile, string type)
        {
            var setting = profile.GetType().GetMethod("AddSettings", new[] { typeof(Type) }).Invoke(profile, new object[] { TypeOf(type) });
            Parameter(setting, "enabled", true);
            return setting;
        }

        public static IEnumerable Settings(ScriptableObject profile) => (IEnumerable)Get(profile, "settings");

        public static ScriptableObject CreateProfile(AtmospherePreset preset, bool combat = false)
        {
            var type = TypeOf("PostProcessProfile");
            if (type == null) throw new InvalidOperationException("Install com.unity.postprocessing first.");
            var profile = ScriptableObject.CreateInstance(type);
            if (!combat)
            {
                var color = Add(profile, "ColorGrading");
                Parameter(color, "gradingMode", "HighDefinitionRange");
                Parameter(color, "tonemapper", "None");
                Set(Get(color, "tonemapper"), "overrideState", preset.OverrideTonemapper);
                Parameter(color, "temperature", preset.Temperature);
                Parameter(color, "tint", preset.Tint);
                Parameter(color, "saturation", preset.Saturation);
                Parameter(color, "contrast", preset.Contrast);
                Parameter(color, "postExposure", preset.Exposure);
                var vignette = Add(profile, "Vignette");
                Parameter(vignette, "intensity", preset.Vignette);
                var bloom = Add(profile, "Bloom");
                Parameter(bloom, "intensity", preset.Bloom);
                Parameter(bloom, "threshold", .75f);
                var aberration = Add(profile, "ChromaticAberration");
                Parameter(aberration, "intensity", preset.ChromaticAberration);
                Parameter(aberration, "fastMode", true);
            }
            var grain = Add(profile, "Grain");
            Parameter(grain, "intensity", combat ? 1f : preset.FilmGrain);
            Parameter(grain, "colored", false);
            return profile;
        }

        public static float Grain(ScriptableObject profile)
        {
            if (profile != null)
                foreach (object setting in Settings(profile))
                    if (setting.GetType().Name == "Grain") return (float)Get(Get(setting, "intensity"), "value");
            return 0;
        }
    }

    internal sealed class NativeAtmosphereStack : IDisposable
    {
        private const string ResourceRoot = "SilentHillPostProcessing/";
        private GameObject root;
        private Camera camera;
        private Component worldVolume, combatVolume;
        private CommandBuffer blit;
        private bool attempted, failed, rendering;
        private readonly Dictionary<AtmospherePreset, ScriptableObject> profiles = new Dictionary<AtmospherePreset, ScriptableObject>();
        private readonly List<ScriptableObject> owned = new List<ScriptableObject>();
        private ScriptableObject combatProfile;

        private ScriptableObject Own(AtmospherePreset preset, bool combat = false)
        {
            var profile = AtmosphereStackFactory.CreateProfile(preset, combat);
            owned.Add(profile);
            return profile;
        }

        private Component Volume(string name, float priority)
        {
            var go = new GameObject(name) { layer = 31, hideFlags = HideFlags.HideAndDontSave };
            go.transform.SetParent(root.transform, false);
            var volume = go.AddComponent(AtmosphereStackFactory.TypeOf("PostProcessVolume"));
            AtmosphereStackFactory.Set(volume, "isGlobal", true);
            AtmosphereStackFactory.Set(volume, "priority", priority);
            AtmosphereStackFactory.Set(volume, "weight", 0f);
            return volume;
        }

        private bool Initialize()
        {
            if (attempted) return camera != null && !failed;
            attempted = true;
            if (GraphicsSettings.currentRenderPipeline != null || AtmosphereStackFactory.TypeOf("PostProcessLayer") == null) return false;
            var resources = Resources.Load(ResourceRoot + "PostProcessResources");
            if (resources == null) return false;
            root = new GameObject("Silent Hill Atmosphere Camera") { hideFlags = HideFlags.HideAndDontSave };
            root.SetActive(false);
            camera = root.AddComponent<Camera>();
            camera.enabled = false;
            camera.cullingMask = 0;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = Color.black;
            camera.renderingPath = RenderingPath.Forward;
            camera.allowHDR = true;
            camera.allowMSAA = false;
            camera.stereoTargetEye = StereoTargetEyeMask.None;
            var layer = root.AddComponent(AtmosphereStackFactory.TypeOf("PostProcessLayer"));
            layer.GetType().GetMethod("Init", new[] { resources.GetType() }).Invoke(layer, new object[] { resources });
            AtmosphereStackFactory.Set(layer, "volumeLayer", (LayerMask)(1 << 31));
            AtmosphereStackFactory.Set(layer, "finalBlitToCameraTarget", false);
            worldVolume = Volume("World profile", 10000);
            combatVolume = Volume("Combat grain", 10001);
            combatProfile = Resources.Load<ScriptableObject>(ResourceRoot + "Combat") ?? Own(new AtmospherePreset("Combat", "Combat"), true);
            AtmosphereStackFactory.Set(combatVolume, "sharedProfile", combatProfile);
            blit = new CommandBuffer { name = "Silent Hill world input" };
            camera.AddCommandBuffer(CameraEvent.BeforeForwardOpaque, blit);
            root.SetActive(true);
            return true;
        }

        public bool Render(RenderTexture source, RenderTexture output, AtmospherePreset preset, bool other, float strength, float grain)
        {
            if (failed || rendering) return false;
            try
            {
                if (!Initialize()) return false;
                if (!profiles.TryGetValue(preset, out var profile))
                {
                    profile = preset.Id == "Original" ? null : !preset.Overridden ? Resources.Load<ScriptableObject>(ResourceRoot + (other ? "Otherworld." : "NormalWorld.") + preset.Id) : null;
                    if (profile == null && preset.Id != "Original") profile = Own(preset);
                    profiles.Add(preset, profile);
                }
                AtmosphereStackFactory.Set(worldVolume, "sharedProfile", profile);
                AtmosphereStackFactory.Set(worldVolume, "weight", profile == null ? 0f : strength);
                float baseGrain = AtmosphereStackFactory.Grain(profile) * strength;
                AtmosphereStackFactory.Set(combatVolume, "weight", Mathf.Clamp01(grain / Mathf.Max(.001f, 1 - baseGrain)));
                blit.Clear();
                blit.Blit(source, BuiltinRenderTextureType.CameraTarget);
                camera.targetTexture = output;
                rendering = true;
                camera.Render();
                return true;
            }
            catch (Exception ex)
            {
                failed = true;
                Debug.LogWarning("Native post-processing unavailable; using world shader: " + ex.Message);
                Dispose();
                return false;
            }
            finally
            {
                if (camera != null) camera.targetTexture = null;
                rendering = false;
            }
        }

        public void Dispose()
        {
            if (camera != null && blit != null) camera.RemoveCommandBuffer(CameraEvent.BeforeForwardOpaque, blit);
            blit?.Release();
            blit = null;
            if (root != null) { root.SetActive(false); Object.Destroy(root); }
            root = null;
            camera = null;
            foreach (var profile in owned)
            {
                foreach (Object setting in AtmosphereStackFactory.Settings(profile)) Object.Destroy(setting);
                Object.Destroy(profile);
            }
            owned.Clear();
            profiles.Clear();
        }
    }
}
