using System;
using UnityEngine;

namespace SilentHillPort.Unity
{
    // Optional presentation only. No synthetic rooms are added to the room database.
    internal static class ExpandedOrphanMap
    {
        private const string Preference = "SHO.ExpandedMap";
        public static bool Enabled => PlayerPrefs.GetInt(Preference, 0) != 0;
        public static string LayoutName => Enabled ? "Expanded" : "Original";

        public static void Toggle()
        {
            PlayerPrefs.SetInt(Preference, Enabled ? 0 : 1);
            PlayerPrefs.Save();
        }

        public static bool Supports(string floor) => floor == "floor1" || floor == "floor2";
        public static int ExtensionWidth(int width) => Mathf.Max(1, Mathf.RoundToInt(width * .25f));

        // Texture coordinates below are top-left, like the original room renderer.
        public static Texture2D Build(Texture2D original, string floor)
        {
            if (!Supports(floor)) throw new ArgumentException("Unsupported expanded floor", nameof(floor));
            int width = original.width, height = original.height;
            int extra = ExtensionWidth(width), total = width + extra;
            Color32[] input = original.GetPixels32();
            var output = new Color32[total * height];
            bool first = floor == "floor1";
            // Floor 1's right-hand corners are outside the corridor and dining
            // room walls. Floor 2 retains the previously approved patch.
            int patchX = Mathf.RoundToInt(width * (first ? .76f : .36f));
            int patchWidth = Mathf.Max(1, Mathf.RoundToInt(width * (first ? .20f : .18f)));
            int patchHeight = Mathf.Max(1, Mathf.RoundToInt(height * (first ? .15f : .13f)));
            int topPatchY = Mathf.RoundToInt(height * (first ? .04f : .40f));
            int bottomPatchY = Mathf.RoundToInt(height * .80f);

            // Repeat a reflected patch of blank parchment, rather than a flat fill.
            // The source is the currently loaded map, including graphics overrides.
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * total;
                int sourceRow = (height - 1 - y) * width;
                Array.Copy(input, sourceRow, output, row + extra, width);
                for (int x = 0; x < extra; x++)
                {
                    int sx = Mathf.Min(width - 1, patchX + Mirror(x + y / 13, patchWidth));
                    int patchY = first && y >= height / 2 ? bottomPatchY : topPatchY;
                    int sy = Mathf.Min(height - 1, patchY + Mirror(y, patchHeight));
                    output[row + x] = input[(height - 1 - sy) * width + sx];
                }
            }

            // Match the original black/brown walls. The connecting ends cross only
            // the blank margin at the left edge; the original red jammed-door marks
            // and the original corridor boundary are left untouched.
            int left = Mathf.RoundToInt(width * .035f);
            int join = extra + Mathf.RoundToInt(width * (first ? .065f : .032f));
            int thickness = Mathf.Max(1, Mathf.RoundToInt(width * .010f));
            void Room(float top, float bottom)
            {
                int y1 = Mathf.RoundToInt(height * top), y2 = Mathf.RoundToInt(height * bottom);
                // Sample an unobstructed patch INSIDE an original room, rather
                // than the pale parchment outside the building. Coordinates are
                // normalized so high-resolution replacement maps also work.
                int roomX = Mathf.RoundToInt(width * (first ? .26f : .80f));
                int roomY = Mathf.RoundToInt(height * (first ? .21f : .25f));
                int roomW = Mathf.Max(1, Mathf.RoundToInt(width * .065f));
                int roomH = Mathf.Max(1, Mathf.RoundToInt(height * .045f));
                for (int y = y1 + thickness; y < y2; y++)
                {
                    for (int x = left + thickness; x < join; x++)
                    {
                        int index = (height - 1 - y) * total + x;
                        Color32 old = output[index];
                        // Preserve the original black walls and red door annotations.
                        if (x >= extra && ((old.r > old.g + 22 && old.r > old.b + 22) ||
                            Math.Max(old.r, Math.Max(old.g, old.b)) < 75)) continue;
                        int sx = Mathf.Min(width - 1, roomX + Mirror(x - left, roomW));
                        int sy = Mathf.Min(height - 1, roomY + Mirror(y - y1, roomH));
                        output[index] = input[(height - 1 - sy) * width + sx];
                    }
                }
                Line(left, y1, join, y1);
                Line(left, y2, join, y2);
                Line(left, y1, left, y2);
            }
            void Line(int x1, int y1, int x2, int y2)
            {
                for (int y = Mathf.Max(0, y1); y <= Mathf.Min(height - 1, y2 + thickness - 1); y++)
                {
                    for (int x = Mathf.Max(0, x1); x <= Mathf.Min(total - 1, x2 + thickness - 1); x++)
                    {
                        int index = (height - 1 - y) * total + x;
                        // Never paint over a red annotation in the original image.
                        Color32 old = output[index];
                        if (x >= extra && old.r > old.g + 22 && old.r > old.b + 22) continue;
                        byte shade = (byte)(36 + (x * 17 + y * 11) % 12);
                        output[index] = new Color32(shade, (byte)(shade - 6), (byte)(shade - 12), 255);
                    }
                }
            }
            if (first)
            {
                Room(.047f, .244f);
                Room(.273f, .456f);
            }
            else Room(.044f, .322f);

            var result = new Texture2D(total, height, TextureFormat.RGBA32, false)
            {
                name = "Expanded map " + floor,
                hideFlags = HideFlags.HideAndDontSave,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            result.SetPixels32(output);
            result.Apply(false, true);
            return result;
        }

        private static int Mirror(int index, int length)
        {
            int offset = index % (length * 2);
            return offset < length ? offset : length * 2 - 1 - offset;
        }
    }
}
