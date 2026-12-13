using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SilentHillPort.Core;
using SilentHillPort.Orphan3;
using UnityEngine;

namespace SilentHillPort.Unity
{
    internal sealed class BorrowedCombatArt : IDisposable
    {
        private sealed class Frame
        {
            public Texture2D Texture;
            public int Duration;
        }

        private readonly Dictionary<string, Texture2D> markers = new Dictionary<string, Texture2D>();
        private Frame[][] markerSequences;
        private Frame[] timing;

        private static Texture2D Load(byte[] bytes)
        {
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            if (!texture.LoadImage(bytes, false))
            {
                UnityEngine.Object.Destroy(texture);
                throw new InvalidDataException("Invalid borrowed combat PNG");
            }
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        private static Texture2D CropVisible(Texture2D source)
        {
            var pixels = source.GetPixels32();
            int left = source.width, right = -1, bottom = source.height, top = -1;
            for (int y = 0; y < source.height; y++)
            for (int x = 0; x < source.width; x++)
            {
                if (pixels[y * source.width + x].a == 0) continue;
                left = Math.Min(left, x); right = Math.Max(right, x);
                bottom = Math.Min(bottom, y); top = Math.Max(top, y);
            }
            if (right < left) return null;
            int w = right - left + 1, h = top - bottom + 1;
            var output = new Color32[w * h];
            for (int y = 0; y < h; y++) Array.Copy(pixels, (bottom + y) * source.width + left, output, y * w, w);
            return Create(w, h, output);
        }

        private static Texture2D Create(int w, int h, Color32[] pixels)
        {
            var texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels32(pixels);
            texture.Apply();
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            return texture;
        }

        public void LoadMarkers(string root)
        {
            try
            {
                var source = Orphan2WeakPointSource.Load(root, out string folder);
                markerSequences = source.Select(sequence => sequence.Select(frame =>
                {
                    Texture2D texture = null;
                    if (!string.IsNullOrEmpty(frame.Graphic) && frame.Graphic != "0")
                    {
                        if (!markers.TryGetValue(frame.Graphic, out texture))
                        {
                            string path = Path.Combine(root, folder, "gfx", "transform0", frame.Graphic + ".png");
                            var original = Load(File.ReadAllBytes(path));
                            try { texture = CropVisible(original); }
                            finally { UnityEngine.Object.Destroy(original); }
                            markers.Add(frame.Graphic, texture);
                        }
                    }
                    return new Frame { Texture = texture, Duration = Math.Max(1, frame.Duration) };
                }).ToArray()).ToArray();
                if (markerSequences.Length != 3 || markerSequences.Any(s => !s.Any(f => f.Texture != null)))
                    throw new InvalidDataException("Incomplete SH2 weak-point art");
            }
            catch (Exception ex)
            {
                markerSequences = null;
                Debug.LogWarning("Borrowed SH2 weak-point indicator unavailable: " + ex.Message);
            }
        }

        public void LoadTiming(string root)
        {
            var result = new List<Frame>();
            Texture2D atlas = null;
            try
            {
                var resources = new Orphan3ResourceDatabase(root);
                var visuals = new Orphan3VisualDatabase(resources);
                const int descriptor = 0x0100017d, clip = 0x01000035;
                var sprite = visuals.Sprite(descriptor);
                var animation = visuals.Animation(clip);
                atlas = Load(resources.Read(sprite.PngId, "png"));
                var source = atlas.GetPixels32();
                for (int group = 0; group < animation.Groups.Length; group++)
                {
                    var parts = Orphan3Compositor.Compose(new Orphan3SceneLayer { Descriptor = descriptor, Animation = clip }, sprite, animation, group, true);
                    Texture2D texture = null;
                    if (parts.Count > 0)
                    {
                        int left = parts.Min(p => p.X), top = parts.Min(p => p.Y);
                        int w = parts.Max(p => p.X + p.Width) - left, h = parts.Max(p => p.Y + p.Height) - top;
                        if (w > 0 && h > 0 && w <= 512 && h <= 512)
                        {
                            var output = new Color32[w * h];
                            foreach (var part in parts)
                            {
                                Orphan3Compositor.ValidateCrop(part, atlas.width, atlas.height);
                                for (int y = 0; y < part.SourceHeight; y++)
                                for (int x = 0; x < part.SourceWidth; x++)
                                {
                                    var pixel = source[(atlas.height - 1 - part.SourceY - y) * atlas.width + part.SourceX + x];
                                    if (pixel.a == 0) continue;
                                    Orphan3Compositor.TransformPixel(part.Transform, part.SourceWidth, part.SourceHeight, x, y, out int dx, out int dy);
                                    int index = (h - 1 - (part.Y - top + dy)) * w + part.X - left + dx;
                                    output[index] = pixel;
                                }
                            }
                            if (output.Any(p => p.a != 0)) texture = Create(w, h, output);
                        }
                    }
                    result.Add(new Frame { Texture = texture, Duration = Math.Max(1, animation.Groups[group].Duration) });
                }
                if (!result.Any(f => f.Texture != null)) throw new InvalidDataException("No visible timing art");
                timing = result.ToArray();
            }
            catch (Exception ex)
            {
                foreach (var frame in result) if (frame.Texture != null) UnityEngine.Object.Destroy(frame.Texture);
                timing = null;
                Debug.Log("Borrowed SH3 timing art unavailable; using PC reticles: " + ex.Message);
            }
            finally { if (atlas != null) UnityEngine.Object.Destroy(atlas); }
        }

        private static Texture2D At(Frame[] sequence, float elapsed)
        {
            if (sequence == null || sequence.Length == 0) return null;
            float time = Math.Max(0f, elapsed) % Math.Max(1, sequence.Sum(f => f.Duration));
            foreach (var frame in sequence)
            {
                if (time < frame.Duration) return frame.Texture;
                time -= frame.Duration;
            }
            return sequence[0].Texture;
        }

        public Texture2D Marker(int point, float elapsed) => markerSequences != null && point >= 0 && point < markerSequences.Length
            ? At(markerSequences[point], elapsed) : null;
        public Texture2D Timing(float elapsed) => At(timing, elapsed);

        public void Dispose()
        {
            foreach (var texture in markers.Values) if (texture != null) UnityEngine.Object.Destroy(texture);
            markers.Clear();
            markerSequences = null;
            if (timing != null) foreach (var frame in timing) if (frame.Texture != null) UnityEngine.Object.Destroy(frame.Texture);
            timing = null;
        }
    }
}
