using System;
using System.Collections.Generic;
using SilentHillPort.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace SilentHillPort.Unity
{
    // Collect only world sprites. GUI controls and native hit coordinates stay on the original surface.
    internal sealed class WorldAtmosphereRenderer : IDisposable
    {
        private struct SpriteDraw
        {
            public Rect Bounds;
            public Texture Texture;
            public Color Tint;
        }

        private readonly List<SpriteDraw> draws = new List<SpriteDraw>();
        private Material spriteMaterial, fallbackMaterial, redMaterial;
        private Mesh quad;
        private RenderTexture source, output;
        private NativeAtmosphereStack stack;
        private AtmospherePreset preset;
        private float strength, combatGrain;
        private int lastFrame = -1;
        private bool failed, otherworld;
        public bool Capturing { get; private set; }

        public void Begin(string root, int game, bool other, bool combat, bool available)
        {
            Capturing = false;
            if (Event.current.type != EventType.Repaint || failed) return;
            var catalog = AtmosphereOptions.Catalog(root, game);
            bool enhanced = TrilogyPreferences.EnhancedGraphics(game);
            float target = enhanced && combat && AtmosphereOptions.CombatGrainEnabled(game) ? catalog.CombatGrain : 0;
            if (lastFrame != Time.frameCount)
            {
                combatGrain = Mathf.MoveTowards(combatGrain, target, Time.unscaledDeltaTime / (target > combatGrain ? catalog.FadeIn : catalog.FadeOut) * Mathf.Max(.01f, catalog.CombatGrain));
                lastFrame = Time.frameCount;
            }
            if (!available || !enhanced) return;
            otherworld = other;
            preset = AtmosphereOptions.Preset(root, game, other);
            strength = preset.Id == "Original" ? 0 : AtmosphereOptions.Strength(game);
            if (strength <= 0 && combatGrain <= 0) return;
            draws.Clear();
            Capturing = true;
        }

        public void Draw(Rect rect, Texture texture)
        {
            if (texture == null) return;
            if (Capturing) draws.Add(new SpriteDraw { Bounds = rect, Texture = texture, Tint = GUI.color });
            else GUI.DrawTexture(rect, texture);
        }

        private void Ensure(int size)
        {
            if (spriteMaterial == null)
            {
                var sprite = Resources.Load<Shader>("WorldAtmosphereSprite");
                var fallback = Resources.Load<Shader>("WorldAtmosphereFallback");
                if (sprite == null || fallback == null || !sprite.isSupported || !fallback.isSupported)
                    throw new InvalidOperationException("Atmosphere shaders unavailable.");
                spriteMaterial = new Material(sprite) { hideFlags = HideFlags.HideAndDontSave };
                fallbackMaterial = new Material(fallback) { hideFlags = HideFlags.HideAndDontSave };
                quad = new Mesh { hideFlags = HideFlags.HideAndDontSave };
                quad.vertices = new[] { Vector3.zero, Vector3.right, Vector3.one - Vector3.forward, Vector3.up };
                quad.uv = new[] { Vector2.zero, Vector2.right, Vector2.one, Vector2.up };
                quad.triangles = new[] { 0, 1, 2, 0, 2, 3 };
                stack = new NativeAtmosphereStack();
            }
            if (source != null && source.width == size) return;
            Release(ref source);
            Release(ref output);
            source = Surface(size);
            output = Surface(size);
        }

        private static RenderTexture Surface(int size)
        {
            var texture = new RenderTexture(size, size, 0, RenderTextureFormat.ARGB32)
            {
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            if (!texture.Create()) throw new InvalidOperationException("Cannot allocate atmosphere surface.");
            return texture;
        }

        public void End(Rect bounds)
        {
            if (!Capturing) return;
            Capturing = false;
            Color previous = GUI.color;
            RenderTexture active = RenderTexture.active;
            try
            {
                int size = Mathf.Clamp(Mathf.RoundToInt(bounds.width * Mathf.Abs(GUI.matrix.m00)), 256, 2048);
                Ensure(size);
                var projection = GL.GetGPUProjectionMatrix(Matrix4x4.Ortho(bounds.xMin, bounds.xMax, 0, bounds.height, -1, 1), true);
                using (var commands = new CommandBuffer { name = "Silent Hill world sprites" })
                {
                    commands.SetRenderTarget(source);
                    commands.ClearRenderTarget(false, true, Color.black);
                    commands.SetViewport(new Rect(0, 0, size, size));
                    var properties = new MaterialPropertyBlock();
                    foreach (var draw in draws)
                    {
                        properties.SetTexture("_MainTex", draw.Texture);
                        properties.SetColor("_Tint", draw.Tint);
                        properties.SetMatrix("_SHOProjection", projection);
                        var r = draw.Bounds;
                        var matrix = Matrix4x4.TRS(new Vector3(r.x, bounds.yMax - r.yMax, 0), Quaternion.identity, new Vector3(r.width, r.height, 1));
                        commands.DrawMesh(quad, matrix, spriteMaterial, 0, 0, properties);
                    }
                    Graphics.ExecuteCommandBuffer(commands);
                }
                bool restoreReds = !otherworld && preset.PreserveReds && strength > 0;
                RenderTexture graded = null;
                try
                {
                    if (restoreReds && redMaterial == null)
                    {
                        var shader = Resources.Load<Shader>("WorldAtmospherePreserveReds");
                        if (shader != null && shader.isSupported)
                            redMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                        else
                        {
                            restoreReds = false;
                            if (!redWarningLogged)
                            {
                                redWarningLogged = true;
                                Debug.LogWarning("Selective red restoration shader unavailable; using normal grading.");
                            }
                        }
                    }
                    if (restoreReds)
                    {
                        graded = RenderTexture.GetTemporary(output.descriptor);
                        graded.filterMode = FilterMode.Point;
                        graded.wrapMode = TextureWrapMode.Clamp;
                    }
                    RenderTexture target = graded != null ? graded : output;
                    RenderGraded(target);
                    if (graded != null)
                    {
                        redMaterial.SetTexture("_OriginalWorld", source);
                        redMaterial.SetVector("_RedSettings", new Vector4(preset.RedSaturation,
                            preset.RedHueWidth, preset.RedMinSaturation, strength));
                        redMaterial.SetVector("_RedLighting", new Vector4(preset.Exposure * strength,
                            preset.Vignette * strength, 0, 0));
                        Graphics.Blit(graded, output, redMaterial);
                    }
                }
                finally
                {
                    if (graded != null)
                    {
                        if (RenderTexture.active == graded) RenderTexture.active = active;
                        RenderTexture.ReleaseTemporary(graded);
                    }
                }
                RenderTexture.active = active;
                GUI.color = Color.white;
                GUI.DrawTexture(bounds, output);
            }
            catch (Exception ex)
            {
                failed = true;
                RenderTexture.active = active;
                Debug.LogWarning("Silent Hill atmosphere disabled: " + ex.Message);
                foreach (var draw in draws)
                {
                    GUI.color = draw.Tint;
                    GUI.DrawTexture(draw.Bounds, draw.Texture);
                }
            }
            finally
            {
                RenderTexture.active = active;
                GUI.color = previous;
                draws.Clear();
            }
        }

        private bool redWarningLogged;

        private void RenderGraded(RenderTexture target)
        {
            if (!stack.Render(source, target, preset, otherworld, strength, combatGrain))
            {
                fallbackMaterial.SetVector("_Grade", new Vector4(preset.Temperature, preset.Tint, preset.Saturation, preset.Contrast) * (.01f * strength));
                fallbackMaterial.SetVector("_Effects", new Vector4(preset.Exposure * strength, preset.Vignette * strength, Mathf.Clamp01(preset.FilmGrain * strength + combatGrain), preset.Bloom * strength));
                fallbackMaterial.SetFloat("_Aberration", preset.ChromaticAberration * strength);
                fallbackMaterial.SetFloat("_NoiseTime", Mathf.Floor(Time.unscaledTime * 30));
                Graphics.Blit(source, target, fallbackMaterial);
            }
        }

        private static void Release(ref RenderTexture texture)
        {
            if (texture == null) return;
            texture.Release();
            UnityEngine.Object.Destroy(texture);
            texture = null;
        }

        public void Dispose()
        {
            stack?.Dispose();
            Release(ref source);
            Release(ref output);
            if (quad != null) UnityEngine.Object.Destroy(quad);
            if (spriteMaterial != null) UnityEngine.Object.Destroy(spriteMaterial);
            if (fallbackMaterial != null) UnityEngine.Object.Destroy(fallbackMaterial);
            if (redMaterial != null) UnityEngine.Object.Destroy(redMaterial);
        }
    }
}
