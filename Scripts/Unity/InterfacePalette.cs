using System.Collections.Generic;
using UnityEngine;

namespace SilentHillPort.Unity
{
    // Global cosmetic preference, independent of the interface layout and world effects.
    // Only explicit interface draw sites call this helper; scene and item art stay native.
    internal static class InterfacePalette
    {
        private const string Preference = "SilentHillPort.General.InterfacePalette";
        private static readonly string[] Names = { "Game Default", "Classic Sepia", "Classic Monochrome" };
        private static readonly Dictionary<Texture2D, Texture2D> Converted = new Dictionary<Texture2D, Texture2D>();
        private static int cachedMode = -1;
        private static int Mode => Mathf.Clamp(PlayerPrefs.GetInt(Preference, 0), 0, Names.Length - 1);
        public static string Name => Names[Mode];

        public static void Cycle()
        {
            PlayerPrefs.SetInt(Preference, (Mode + 1) % Names.Length);
            PlayerPrefs.Save();
            Clear();
        }

        private static Color32 ConvertPixel(Color32 pixel, int mode)
        {
            if (mode == 0) return pixel;
            int luma = (299 * pixel.r + 587 * pixel.g + 114 * pixel.b + 500) / 1000;
            if (mode == 2) return new Color32((byte)luma, (byte)luma, (byte)luma, pixel.a);
            return new Color32((byte)luma, (byte)((luma * 232 + 127) / 255),
                (byte)((luma * 190 + 127) / 255), pixel.a);
        }

        public static Color Tint(Color color)
        {
            int mode = Mode;
            if (mode == 0) return color;
            return ConvertPixel((Color32)color, mode);
        }

        public static Texture2D TextureFor(Texture2D original)
        {
            int mode = Mode;
            if (original == null || mode == 0) return original;
            if (cachedMode != mode)
            {
                Clear();
                cachedMode = mode;
            }
            if (Converted.TryGetValue(original, out var cached)) return cached;
            if (!original.isReadable) return original;
            // Limit the cache (e.g. when a mod generates varying notebook panel sizes).
            if (Converted.Count >= 512) Clear();
            cachedMode = mode;
            Color32[] pixels = original.GetPixels32();
            for (int i = 0; i < pixels.Length; i++) pixels[i] = ConvertPixel(pixels[i], mode);
            var texture = new Texture2D(original.width, original.height, TextureFormat.RGBA32, false)
            {
                name = original.name + " (interface palette)",
                filterMode = original.filterMode,
                wrapMode = original.wrapMode,
                hideFlags = HideFlags.HideAndDontSave
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            Converted.Add(original, texture);
            return texture;
        }

        public static void Clear()
        {
            foreach (var texture in Converted.Values)
                if (texture != null) Object.Destroy(texture);
            Converted.Clear();
            cachedMode = -1;
        }
    }
}
