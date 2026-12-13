using UnityEngine;

namespace SilentHillPort.Unity
{
    internal static class PointerDebugOverlay
    {
        private static string Key(int game) => "SHO.PointerDebug." + game;
        public static bool Enabled(int game) => PlayerPrefs.GetInt(Key(game), 0) != 0;
        public static string ToggleLabel(int game) => "Show Pointer Position: " + (Enabled(game) ? "ON" : "OFF");

        public static void SetEnabled(int game, bool enabled)
        {
            PlayerPrefs.SetInt(Key(game), enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void Toggle(int game) => SetEnabled(game, !Enabled(game));

        public static void Draw(Vector2 mouse, Vector2 native, string space, Rect bounds)
        {
            if (Event.current.type != EventType.Repaint || !Application.isFocused || !bounds.Contains(mouse))
                return;

            // Draw directly at the unmodified input position, never the art offset.
            Color previous = GUI.color;
            bool previousEnabled = GUI.enabled;
            try
            {
                GUI.enabled = true;
                GUI.color = Color.black;
                GUI.DrawTexture(new Rect(mouse.x - 6, mouse.y - 1.5f, 12, 3), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(mouse.x - 1.5f, mouse.y - 6, 3, 12), Texture2D.whiteTexture);
                GUI.color = Color.magenta;
                GUI.DrawTexture(new Rect(mouse.x - 5, mouse.y - .5f, 10, 1), Texture2D.whiteTexture);
                GUI.DrawTexture(new Rect(mouse.x - .5f, mouse.y - 5, 1, 10), Texture2D.whiteTexture);

                var style = new GUIStyle(GUI.skin.label) { fontSize = 9, padding = new RectOffset(3, 3, 0, 0) };
                style.normal.textColor = Color.magenta;
                var content = new GUIContent(space + " X:" + Mathf.FloorToInt(native.x) + " Y:" + Mathf.FloorToInt(native.y));
                Vector2 size = style.CalcSize(content);
                size.y = Mathf.Max(12, size.y);
                float x = mouse.x + 8;
                float y = mouse.y - size.y - 5;
                if (x + size.x > bounds.xMax) x = mouse.x - size.x - 8;
                if (y < bounds.yMin) y = mouse.y + 7;
                x = Mathf.Clamp(x, bounds.xMin, Mathf.Max(bounds.xMin, bounds.xMax - size.x));
                y = Mathf.Clamp(y, bounds.yMin, Mathf.Max(bounds.yMin, bounds.yMax - size.y));
                var label = new Rect(x, y, size.x, size.y);
                GUI.color = new Color(0, 0, 0, .9f);
                GUI.DrawTexture(label, Texture2D.whiteTexture);
                GUI.color = Color.white;
                GUI.Label(label, content, style);
            }
            finally
            {
                GUI.color = previous;
                GUI.enabled = previousEnabled;
            }
        }
    }
}
