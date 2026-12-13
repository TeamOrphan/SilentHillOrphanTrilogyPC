using UnityEngine;

namespace SilentHillPort.Unity
{
    // Presentation only: no writes to either combat controller or its clocks.
    internal static class CriticalTimingVisual
    {
        private const string Prefix = "SilentHillPort.General.Timing.";
        private static Texture2D wheel, ring, hand;
        private static float cachedEnd = -1;
        private static bool cachedRed, cachedReverse;
        private static float ringThickness = -1;
        private const int HandResolution = 128;
        private static Color32[] handPixels;
        private static int handAngle = int.MinValue;

        private static Texture2D RotatedHand(float turns)
        {
            if (hand == null)
            {
                hand = new Texture2D(HandResolution, HandResolution, TextureFormat.RGBA32, false);
                hand.hideFlags = HideFlags.HideAndDontSave;
                hand.filterMode = FilterMode.Bilinear;
                hand.wrapMode = TextureWrapMode.Clamp;
                handPixels = new Color32[HandResolution * HandResolution];
                handAngle = int.MinValue;
            }
            int angle = Mathf.RoundToInt(turns * 360f);
            if (angle == handAngle) return hand;
            handAngle = angle;
            float radians = angle * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            for (int y = 0; y < HandResolution; y++)
            {
                for (int x = 0; x < HandResolution; x++)
                {
                    float px = (x + .5f) / HandResolution * 2f - 1f;
                    float py = (y + .5f) / HandResolution * 2f - 1f;
                    float along = px * sin + py * cos;
                    float across = Mathf.Abs(px * cos - py * sin);
                    // A tapered, high-contrast pointer, long enough to reach the wedge.
                    float width = along > .72f ? Mathf.Lerp(.085f, .015f, (along - .72f) / .17f) : .065f;
                    bool visible = along >= -.12f && along <= .89f && across <= width;
                    handPixels[y * HandResolution + x] = visible
                        ? new Color32(245, 240, 222, 255) : new Color32(0, 0, 0, 0);
                }
            }
            hand.SetPixels32(handPixels);
            hand.Apply(false, false);
            return hand;
        }
        public static int Mode => Mathf.Clamp(PlayerPrefs.GetInt(Prefix + "Mode", 0), 0, 2);
        public static string Name => new[] { "Original", "Radial", "Shrinking Circle" }[Mode];
        public static void Cycle() { PlayerPrefs.SetInt(Prefix + "Mode", (Mode + 1) % 3); PlayerPrefs.Save(); }
        public static bool Red => PlayerPrefs.GetInt(Prefix + "Red", 0) != 0;
        public static void ToggleColor() { PlayerPrefs.SetInt(Prefix + "Red", Red ? 0 : 1); PlayerPrefs.Save(); }
        public static float Get(string key, float fallback) => PlayerPrefs.GetFloat(Prefix + key, fallback);
        public static void Set(string key, float value) { PlayerPrefs.SetFloat(Prefix + key, value); PlayerPrefs.Save(); }

        private static Texture2D Make(int size, System.Func<float, float, Color> pixel)
        {
            var result = new Texture2D(size, size, TextureFormat.RGBA32, false);
            result.hideFlags = HideFlags.HideAndDontSave;
            result.filterMode = FilterMode.Bilinear;
            var colors = new Color[size * size];
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                colors[y * size + x] = pixel((x + .5f) / size * 2 - 1, (y + .5f) / size * 2 - 1);
            result.SetPixels(colors); result.Apply();
            return result;
        }

        private static void DrawRing(Vector2 center, float radius, Color color)
        {
            float thickness = Mathf.Clamp(Get("RingThickness",1),.5f,3f);
            if (ring == null || ringThickness != thickness)
            {
                if (ring != null) Object.Destroy(ring);
                ringThickness = thickness;
                ring = Make(128, (x, y) => Mathf.Abs(Mathf.Sqrt(x*x+y*y) - .90f) < .035f*thickness ? Color.white : Color.clear);
            }
            GUI.color = color;
            GUI.DrawTexture(new Rect(center.x-radius, center.y-radius, radius*2, radius*2), ring);
        }

        public static bool Draw(Vector2 center, float scale, float progress, float end, bool aligned)
        {
            if (Mode == 0) return false;
            if (Event.current.type != EventType.Repaint) return true;
            float p = Mathf.Clamp01(progress);
            end = Mathf.Clamp(end, .5001f, 1f);
            float size = Mathf.Clamp(Get(Mode == 1 ? "RadialScale" : "RingScale", 1), .5f, 2f) * scale;
            center += new Vector2(Get("OffsetX", 0), Get("OffsetY", 0)) * scale;
            Color old = GUI.color;
            Matrix4x4 matrix = GUI.matrix;
            try
            {
                if (Mode == 1)
                {
                    bool reverse = Get("Reverse",0)>0;
                    if (wheel == null || cachedEnd != end || cachedRed != Red || cachedReverse != reverse)
                    {
                        if (wheel != null) Object.Destroy(wheel);
                        cachedEnd = end; cachedRed = Red; cachedReverse = reverse;
                        Color wedge = Red ? new Color(.62f,.06f,.06f) : new Color(.06f,.36f,.12f);
                        wheel = Make(128, (x,y) =>
                        {
                            float r = Mathf.Sqrt(x*x+y*y);
                            if (r > .98f) return Color.clear;
                            if (r > .94f) return new Color(.8f,.77f,.67f);
                            float angle = Mathf.Repeat(Mathf.Atan2(reverse ? -x : x,y)/(2*Mathf.PI), 1);
                            return angle >= .5f && angle <= end ? wedge : Color.black;
                        });
                    }
                    float radius = 22 * size;
                    var bounds = new Rect(center.x-radius,center.y-radius,radius*2,radius*2);
                    GUI.color = Color.white; GUI.DrawTexture(bounds, wheel);
                    GUI.DrawTexture(bounds, RotatedHand(p * (reverse ? -1f : 1f)));
                    GUI.DrawTexture(new Rect(center.x-size,center.y-size,2*size,2*size), Texture2D.whiteTexture);
                }
                else
                {
                    float target = 8 * size;
                    float radius = p < .5f ? Mathf.Lerp(32*size,target,p/.5f) : p <= end ? target : Mathf.Lerp(target,2*size,(p-end)/Mathf.Max(.001f,1-end));
                    DrawRing(center, target, new Color(.85f,.83f,.76f));
                    DrawRing(center, radius, aligned ? (Get("RingRed",0)>0 ? new Color(1f,.22f,.18f) : new Color(.25f,1f,.35f)) : Color.white);
                    GUI.color = Color.white;
                    GUI.DrawTexture(new Rect(center.x-4*size,center.y-.5f*size,8*size,size),Texture2D.whiteTexture);
                    GUI.DrawTexture(new Rect(center.x-.5f*size,center.y-4*size,size,8*size),Texture2D.whiteTexture);
                }
            }
            finally { GUI.matrix = matrix; GUI.color = old; }
            return true;
        }
    }
}
