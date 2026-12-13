using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentHillPort.Unity
{
    // Original SH3 tile order: BL, L, TL, T, TR, R, BR, B, C.
    // Compose in integer logical pixels before presenting at any screen scale.
    internal sealed class NotebookFrame : IDisposable
    {
        private readonly Color32[][] tiles = new Color32[9][];
        private readonly Color32 fallback;
        private readonly Color32 center;
        private readonly Dictionary<(int, int, bool), Texture2D> cache = new Dictionary<(int, int, bool), Texture2D>();
        public bool Available { get; }

        public NotebookFrame(Func<int, Texture2D> provider, bool sepia = false)
        {
            fallback = sepia ? new Color32(234, 213, 174, 255) : new Color32(235, 230, 215, 255);
            center = fallback;
            Available = true;
            for (int i = 0; i < tiles.Length; i++)
            {
                var tile = provider(i);
                if (tile == null || tile.width != 16 || tile.height != 16 || !tile.isReadable)
                {
                    Available = false;
                    continue;
                }
                tiles[i] = tile.GetPixels32();
            }
            if (Available)
            {
                // Use the dominant opaque paper color. The repeated center tile
                // contains visible small marks; avoid repeating them across panels.
                var frequencies = new Dictionary<Color32, int>();
                int best = 0;
                foreach (var pixel in tiles[8])
                {
                    if (pixel.a < 250) continue;
                    frequencies.TryGetValue(pixel, out int count);
                    frequencies[pixel] = ++count;
                    if (count > best)
                    {
                        center = pixel;
                        best = count;
                    }
                }
            }
        }

        public void Draw(Rect rect, bool symmetric = false, bool highlighted = false)
        {
            if (Event.current.type != EventType.Repaint || rect.width <= 0 || rect.height <= 0) return;
            Color previous = GUI.color;
            try
            {
                GUI.color = new Color(1, 1, 1, previous.a);
                if (Available)
                {
                    int w = Mathf.Max(1, Mathf.RoundToInt(rect.width));
                    int h = Mathf.Max(1, Mathf.RoundToInt(rect.height));
                    GUI.DrawTexture(rect, InterfacePalette.TextureFor(GetFrame(w, h, symmetric)));
                }
                else
                {
                    GUI.color = InterfacePalette.Tint(fallback);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                }
                if (highlighted)
                {
                    GUI.color = new Color(.78f, .57f, .18f, .19f);
                    GUI.DrawTexture(rect, Texture2D.whiteTexture);
                }
            }
            finally { GUI.color = previous; }
        }

        private Texture2D GetFrame(int w, int h, bool symmetric)
        {
            var key = (w, h, symmetric);
            if (cache.TryGetValue(key, out var texture)) return texture;
            // Bound cache size in case a mod uses continually varying panel sizes.
            if (cache.Count >= 256) Dispose();
            int size = Mathf.Max(1, Mathf.Min(16, Mathf.FloorToInt(Mathf.Min(w, h) / 2.5f)));
            var output = new Color32[w * h];
            for (int y = 0; y < h; y++)
            {
                for (int x = 0; x < w; x++)
                {
                    bool left = x < size, right = x >= w - size;
                    bool top = y < size, bottom = y >= h - size;
                    int index = top ? (left ? (symmetric ? 4 : 2) : right ? 4 : 3)
                        : bottom ? (left ? (symmetric ? 6 : 0) : right ? 6 : 7)
                        : left ? (symmetric ? 5 : 1) : right ? 5 : 8;
                    Color32 pixel = center;
                    if (index != 8)
                    {
                        int tx = left ? x : right ? x - (w - size) : (x - size) % size;
                        int ty = top ? y : bottom ? y - (h - size) : (y - size) % size;
                        int sx = Mathf.Clamp(tx * 16 / size, 0, 15);
                        int sy = Mathf.Clamp(ty * 16 / size, 0, 15);
                        if (left && symmetric) sx = 15 - sx;
                        pixel = Over(center, tiles[index][(15 - sy) * 16 + sx]);
                    }
                    output[(h - 1 - y) * w + x] = pixel;
                }
            }
            texture = new Texture2D(w, h, TextureFormat.RGBA32, false);
            texture.SetPixels32(output);
            texture.Apply(false, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            cache.Add(key, texture);
            return texture;
        }

        private static Color32 Over(Color32 back, Color32 front)
        {
            int a = front.a, b = 255 - a;
            return new Color32((byte)((front.r * a + back.r * b + 127) / 255),
                (byte)((front.g * a + back.g * b + 127) / 255),
                (byte)((front.b * a + back.b * b + 127) / 255), 255);
        }

        public void Dispose()
        {
            foreach (var texture in cache.Values)
                if (texture != null) UnityEngine.Object.Destroy(texture);
            cache.Clear();
        }
    }
}
