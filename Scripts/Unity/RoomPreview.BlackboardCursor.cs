using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private bool TryDrawBlackboardChalkCursor(Vector2 position, bool dialogue)
        {
            if (gameRuntime.IsSequel || runtime.RoomId != "blackboardPuzzle" ||
                dialogue || inventoryOpen || target != null || cursorOverAction ||
                !ready || preparingRoom || dissolveRemaining > 0 || !InsideRoom(position) ||
                new Rect(4, 4, 26, 26).Contains(position))
                return false;

            // Verified native item 7k, slot 4 returns jj. The original icon
            // is 14x13; use logical dimensions even with a larger replacement.
            if (!images.TryGetValue("jj", out var chalk)) return false;
            if (cursorSettings == null) cursorSettings = GetComponentInParent<ScriptBootstrap>();
            Vector2 offset = cursorSettings != null
                ? cursorSettings.blackboardChalkCursorOffset
                : new Vector2(6f, -5.5f);
            Vector2 center = position + offset;
            float width = W(chalk), height = H(chalk);
            PCGamepadInput.RequestSystemCursor(false);
            GUI.DrawTexture(new Rect(center.x - width / 2, center.y - height / 2, width, height), chalk);
            return true;
        }
    }
}
