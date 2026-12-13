using UnityEngine;

namespace SilentHillPort.Unity
{
    /// <summary>Read-only selector title with fixed ink in every IMGUI state.</summary>
    internal static class InteractionNameLabel
    {
        private static GUIStyle Ink(int fontSize, Color color, TextAnchor alignment)
        {
            var style = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = alignment,
                wordWrap = true,
                richText = false,
                padding = new RectOffset(0, 0, 0, 0)
            };
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = color;
            style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = color;
            return style;
        }

        public static void Draw(Rect bounds, string name, int fontSize = 11, TextAnchor alignment = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint || string.IsNullOrEmpty(name) || bounds.width <= 0)
                return;

            Color previousColor = GUI.color;
            Color previousContent = GUI.contentColor;
            bool previousEnabled = GUI.enabled;
            try
            {
                GUI.color = Color.white;
                GUI.contentColor = Color.white;
                GUI.enabled = true;
                var outline = Ink(fontSize, Color.black, alignment);
                var text = Ink(fontSize, Color.white, alignment);
                var content = new GUIContent(name);
                // Both styles have identical geometry. Do not reuse a style
                // whose hover color could be different from the normal ink.
                while (text.fontSize > 8 && text.CalcHeight(content, bounds.width) > bounds.height)
                {
                    text.fontSize--;
                    outline.fontSize = text.fontSize;
                }
                for (int dy = -1; dy <= 1; dy++)
                    for (int dx = -1; dx <= 1; dx++)
                        if (dx != 0 || dy != 0)
                            GUI.Label(new Rect(bounds.x + dx, bounds.y + dy, bounds.width, bounds.height), content, outline);
                GUI.Label(bounds, content, text);
            }
            finally
            {
                GUI.enabled = previousEnabled;
                GUI.color = previousColor;
                GUI.contentColor = previousContent;
            }
        }
    }
}
