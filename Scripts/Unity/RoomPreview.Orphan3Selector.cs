using System;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        // Only presentation is borrowed from SH3. All action dispatch remains
        // in this session's own room runtime and existing inventory flow.
        private Texture2D borrowedSelectorBase;
        private Texture2D[] borrowedSelectorHighlights;
        private Texture2D borrowedMouth, borrowedMouthSelected;
        private string BorrowedSelectorPreference => gameRuntime.PreferencePrefix + "Orphan3Selector";
        private bool BorrowedSelectorAvailable => borrowedSelectorBase != null &&
            borrowedSelectorHighlights != null && (gameRuntime.IsSequel || borrowedMouth != null);
        private bool UseBorrowedSelector => BorrowedSelectorAvailable &&
            PlayerPrefs.GetInt(BorrowedSelectorPreference, 0) != 0;

        private byte[] ReadBorrowedSelectorResource(string relative)
        {
            string path = replacementGraphics ? ResourceResolver.Resolve(resourceRoot, relative) :
                Path.Combine(resourceRoot, relative);
            return File.ReadAllBytes(path);
        }

        private void LoadBorrowedSelector()
        {
            Texture2D atlas = null;
            try
            {
                // Require the source title's installed assets, not a third-game
                // runtime or a bundled copy. Only these two resources are needed.
                const string descriptorPath = "sh3/volumes/01/0100019c.bin";
                const string pngPath = "sh3/volumes/02/0200007e.png";
                if (!File.Exists(Path.Combine(resourceRoot, descriptorPath)) ||
                    !File.Exists(Path.Combine(resourceRoot, pngPath))) return;
                var sprite = Orphan3Sprite.Decode(ReadBorrowedSelectorResource(descriptorPath));
                if (sprite.PngId != 0x0200007e || sprite.Frames.Length < 4)
                    throw new InvalidDataException("Unexpected SH3 selector descriptor.");
                atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false);
                if (!atlas.LoadImage(ReadBorrowedSelectorResource(pngPath), false))
                    throw new InvalidDataException("Cannot decode SH3 selector PNG.");
                bool sepia = !gameRuntime.IsSequel;
                borrowedSelectorBase = BorrowedFrame(atlas, sprite, 0, sepia);
                if (borrowedSelectorBase.width < 45 || borrowedSelectorBase.height < 35)
                    throw new InvalidDataException("Invalid composite selector extent.");
                // Match the working SH3 defaults: Hand, Eye, Item. The three
                // highlight frames are independent native graphic crops.
                borrowedSelectorHighlights = new Texture2D[3];
                int[] frames = { 2, 1, 3 };
                for (int i = 0; i < frames.Length; i++)
                {
                    borrowedSelectorHighlights[i] = BorrowedFrame(atlas, sprite, frames[i], sepia);
                    if (borrowedSelectorHighlights[i].width >= borrowedSelectorBase.width)
                        throw new InvalidDataException("Invalid selector highlight extent.");
                }
                if (sepia)
                {
                    if (!images.ContainsKey("OMS_menu") || !images.ContainsKey("OMS_symbols"))
                        throw new InvalidDataException("Original Mouth artwork unavailable.");
                    borrowedMouth = BuildBorrowedMouth(false);
                    borrowedMouthSelected = BuildBorrowedMouth(true);
                }
                trace?.WriteLine("Optional SH3 selector loaded; sepia=" + sepia +
                    " Mouth=" + (borrowedMouth != null));
            }
            catch (Exception ex)
            {
                ReleaseBorrowedSelector();
                trace?.WriteLine("Optional SH3 selector unavailable: " + ex.Message);
            }
            finally { if (atlas != null) Destroy(atlas); }
        }

        private static Color32 SelectorSepia(Color32 pixel)
        {
            // Luminance-preserving warm ramp; black stays black, bright ink
            // becomes parchment. Never alter alpha or the source asset.
            float luma = (.299f * pixel.r + .587f * pixel.g + .114f * pixel.b) / 255f;
            return new Color32((byte)Mathf.RoundToInt(luma * 255f),
                (byte)Mathf.RoundToInt(luma * 232f), (byte)Mathf.RoundToInt(luma * 190f), pixel.a);
        }

        private static Texture2D NewSelectorTexture(int width, int height, Color32[] pixels, bool readable = false)
        {
            var result = new Texture2D(width, height, TextureFormat.RGBA32, false);
            result.SetPixels32(pixels);
            result.Apply(false, false);
            result.filterMode = FilterMode.Point;
            result.wrapMode = TextureWrapMode.Clamp;
            return result;
        }

        private static Texture2D BorrowedFrame(Texture2D atlas, Orphan3Sprite sprite, int index, bool sepia, bool readable = false)
        {
            int[] logical = sprite.Frames[index];
            int[] crop = sprite.Rectangles[logical[0]];
            int w = crop[2], h = crop[3];
            if (w <= 0 || h <= 0 || crop[0] < 0 || crop[1] < 0 ||
                crop[0] > atlas.width - w || crop[1] > atlas.height - h)
                throw new InvalidDataException("Selector frame outside PNG.");
            int transform = Orphan3Compositor.MapTransform(logical[1]);
            int dw = transform >= 4 ? h : w, dh = transform >= 4 ? w : h;
            Color32[] source = atlas.GetPixels32(), output = new Color32[dw * dh];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Orphan3Compositor.TransformPixel(transform, w, h, x, y, out int dx, out int dy);
                    Color32 pixel = source[(atlas.height - 1 - crop[1] - y) * atlas.width + crop[0] + x];
                    output[(dh - 1 - dy) * dw + dx] = sepia ? SelectorSepia(pixel) : pixel;
                }
            return NewSelectorTexture(dw, dh, output, readable);
        }

        private static Color32 SelectorOver(Color32 back, Color32 front)
        {
            float a = front.a / 255f, b = back.a / 255f * (1f - a), total = a + b;
            if (total <= 0f) return new Color32(0, 0, 0, 0);
            return new Color32((byte)Mathf.RoundToInt((front.r * a + back.r * b) / total),
                (byte)Mathf.RoundToInt((front.g * a + back.g * b) / total),
                (byte)Mathf.RoundToInt((front.b * a + back.b * b) / total),
                (byte)Mathf.RoundToInt(total * 255f));
        }

        private static void PaintMouthLayer(Color32[] output, int w, int h, Rect crop,
            Texture2D source, Rect placement)
        {
            Color32[] pixels = source.GetPixels32();
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    var point = new Vector2(crop.x + x + .5f, crop.y + y + .5f);
                    if (!placement.Contains(point)) continue;
                    int sx = Mathf.Clamp((int)((point.x - placement.x) * source.width / placement.width), 0, source.width - 1);
                    int sy = Mathf.Clamp((int)((point.y - placement.y) * source.height / placement.height), 0, source.height - 1);
                    int dest = (h - 1 - y) * w + x;
                    output[dest] = SelectorOver(output[dest], pixels[(source.height - 1 - sy) * source.width + sx]);
                }
        }

        private Texture2D BuildBorrowedMouth(bool selected)
        {
            // Extract SH1's original bottom action from the same logical
            // layers used by DrawInteraction. No reconstructed Mouth glyph.
            const int w = 28, h = 24;
            var pixels = new Color32[w * h];
            var crop = new Rect(-14, 9, w, h);
            PaintMouthLayer(pixels, w, h, crop, images["OMS_menu"], new Rect(-31, -30, 63, 61));
            if (selected && images.TryGetValue("OMS_selected", out var highlight))
            {
                float hw = W(highlight), hh = H(highlight);
                PaintMouthLayer(pixels, w, h, crop, highlight, new Rect(-hw / 2, 20 - hh / 2, hw, hh));
            }
            PaintMouthLayer(pixels, w, h, crop, images["OMS_symbols"], new Rect(-25, -22, 51, 45));
            for (int i = 0; i < pixels.Length; i++)
            {
                Color32 ink = SelectorSepia(pixels[i]);
                if (selected && !images.ContainsKey("OMS_selected"))
                    ink = new Color32((byte)Mathf.Min(255, ink.r + 30),
                        (byte)Mathf.Min(255, ink.g + 24), (byte)Mathf.Min(255, ink.b + 12), ink.a);
                pixels[i] = ink;
            }
            return NewSelectorTexture(w, h, pixels);
        }

        private static Rect BorrowedHit(Rect art, float x, float y)
        {
            float w = art.width * .32f, h = art.height * .62f;
            return new Rect(art.x + art.width * x - w / 2, art.y + art.height * y - h / 2, w, h);
        }

        private void BorrowedSelectorLayout(out Rect art, out Rect[] hits, out Rect bounds)
        {
            float scale = Mathf.Min(1f, 92f / borrowedSelectorBase.width, 70f / borrowedSelectorBase.height);
            float w = borrowedSelectorBase.width * scale, h = borrowedSelectorBase.height * scale;
            bool mouth = !gameRuntime.IsSequel;
            // Extend the diagonal after the backpack. The total bounds also
            // include the slight overhang of the original diagonal hit areas.
            var local = new Rect(0, 0, w, h);
            float left = 0, top = -.01f * h, right = (mouth ? 1.32f : 1f) * w;
            float bottom = (mouth ? 1.30f : 1.06f) * h;
            float totalW = right - left, totalH = bottom - top;
            float x = Mathf.Clamp(clickOrigin.x - totalW / 2, 4, 252 - totalW);
            float y = Mathf.Clamp(clickOrigin.y - totalH / 2, 35, 252 - totalH);
            art = new Rect(x - left, y - top, local.width, local.height);
            hits = new Rect[mouth ? 4 : 3];
            hits[0] = BorrowedHit(art, .17f, .30f); // Hand
            hits[1] = BorrowedHit(art, .50f, .50f); // Eye
            hits[2] = BorrowedHit(art, .83f, .75f); // Item
            if (mouth) hits[3] = BorrowedHit(art, 1.16f, .99f);
            bounds = new Rect(x, y, totalW, totalH);
        }

        private bool BorrowedSelectorNear(Vector2 point)
        {
            if (!UseBorrowedSelector) return false;
            BorrowedSelectorLayout(out _, out _, out Rect bounds);
            return new Rect(bounds.x - 14, bounds.y - 14, bounds.width + 28, bounds.height + 28).Contains(point);
        }

        private bool DrawBorrowedSelector(bool canAct, bool eye, int hand, bool mouth)
        {
            if (!UseBorrowedSelector) return false;
            BorrowedSelectorLayout(out Rect art, out Rect[] hits, out Rect bounds);
            bool[] available = { canAct && hand != 0, canAct && eye,
                canAct && !IsMapView && runtime.State.Inventory.Count > 0, canAct && mouth };
            string[] labels = { T("Hand"), T("Eye"), T("Item interaction"), T("Mouth (Orphan 1)") };
            if (!string.IsNullOrEmpty(targetName))
            {
                float width = Mathf.Min(160, 2 * Mathf.Min(bounds.center.x, 256 - bounds.center.x));
                InteractionNameLabel.Draw(new Rect(bounds.center.x - width / 2, bounds.yMin - 33, width, 32), targetName);
            }
            if (Event.current.type == EventType.Repaint)
            {
                var old = GUI.color;
                GUI.color = Color.white;
                try
                {
                    GUI.DrawTexture(art, InterfacePalette.TextureFor(borrowedSelectorBase));
                    float scale = art.width / borrowedSelectorBase.width;
                    for (int i = 0; i < 3; i++)
                    {
                        if (!available[i] || !hits[i].Contains(Event.current.mousePosition)) continue;
                        Texture2D t = borrowedSelectorHighlights[i];
                        GUI.DrawTexture(new Rect(hits[i].center.x - t.width * scale / 2,
                            hits[i].center.y - t.height * scale / 2, t.width * scale, t.height * scale), t);
                    }
                    if (hits.Length == 4)
                        GUI.DrawTexture(hits[3], available[3] && hits[3].Contains(Event.current.mousePosition) ?
                            borrowedMouthSelected : InterfacePalette.TextureFor(borrowedMouth), ScaleMode.ScaleToFit);
                }
                finally { GUI.color = old; }
            }
            bool previous = GUI.enabled;
            try
            {
                for (int i = 0; i < hits.Length; i++)
                {
                    GUI.enabled = previous && available[i];
                    if (!ActionButton(hits[i], new GUIContent("", labels[i]), GUIStyle.none, i == 2 ? "" : null)) continue;
                    if (i == 0) Act(hand);
                    else if (i == 1) Act(9);
                    else if (i == 2) OpenInventory();
                    else Act(17);
                    return true;
                }
            }
            finally { GUI.enabled = previous; }
            return true;
        }

        private void DrawBorrowedSelectorOption(Rect rect)
        {
            bool previous = GUI.enabled;
            GUI.enabled = previous && BorrowedSelectorAvailable;
            string name = !BorrowedSelectorAvailable ? T("Requires Orphan 3 graphics") :
                T("Interaction interface") + ": " + (UseBorrowedSelector ?
                    (gameRuntime.IsSequel ? "Orphan 3" : T("Orphan 3 (sepia)")) : T("Original"));
            if (ActionButton(rect, name))
            {
                PlayerPrefs.SetInt(BorrowedSelectorPreference, UseBorrowedSelector ? 0 : 1);
                PlayerPrefs.Save();
                target = null;
            }
            GUI.enabled = previous;
        }

        private void ReleaseBorrowedSelector()
        {
            if (borrowedSelectorBase != null) Destroy(borrowedSelectorBase);
            if (borrowedSelectorHighlights != null)
                foreach (var texture in borrowedSelectorHighlights)
                    if (texture != null) Destroy(texture);
            if (borrowedMouth != null) Destroy(borrowedMouth);
            if (borrowedMouthSelected != null) Destroy(borrowedMouthSelected);
            borrowedSelectorBase = borrowedMouth = borrowedMouthSelected = null;
            borrowedSelectorHighlights = null;
        }
    }
}
