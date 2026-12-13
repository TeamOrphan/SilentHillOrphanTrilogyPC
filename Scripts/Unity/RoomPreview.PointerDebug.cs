using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private void DrawPointerPositionDebug()
        {
            if (Event.current.type != EventType.Repaint || !PointerDebugOverlay.Enabled(gameRuntime.IsSequel ? 1 : 0))
                return;

            Vector2 mouse = Event.current.mousePosition;
            float scale = DisplayScale;
            if (scale <= 0) return;
            // DrawInterface has ended the room clip, but still uses its logical matrix.
            var bounds = new Rect(128 - Screen.width / (2 * scale), 128 - Screen.height / (2 * scale),
                Screen.width / scale, Screen.height / scale);
            bool inRoom = InsideRoom(mouse) && !inventoryOpen && !IsMapView;
            PointerDebugOverlay.Draw(mouse, inRoom ? ToRoom(mouse) : mouse, inRoom ? "Room" : "UI", bounds);
        }
    }
}
