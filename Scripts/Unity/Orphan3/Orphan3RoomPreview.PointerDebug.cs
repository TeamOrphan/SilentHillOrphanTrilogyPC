using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private void DrawPointerPositionDebug(float roomX, float roomY, float viewWidth, float viewHeight,
            Vector2 origin, float artScale, float panelWidth, float panelHeight)
        {
            if (Event.current.type != EventType.Repaint || !PointerDebugOverlay.Enabled(2) || diagnostics || pauseOpen)
                return;

            Vector2 mouse = Event.current.mousePosition;
            Vector2 local = mouse - new Vector2(roomX, roomY);
            Vector2 native = local;
            string space = "UI";
            bool inside = new Rect(0, 0, viewWidth, viewHeight).Contains(local);
            bool puzzle = !HasMessage && narrative < 0 && !puzzleDeath && runtime.State.PendingMode >= 1 && runtime.State.PendingMode <= 6;
            if (inside && puzzle && puzzleScale > 0)
            {
                native = (local - puzzleOrigin) / puzzleScale;
                if (new Rect(0, 0, 240, 320).Contains(native)) space = "Puzzle";
                else native = local;
            }
            else if (inside && !inventoryOpen && !mapOpen && !puzzleDeath && !HasMessage && narrative < 0 && runtime.State.PendingMode == 0 && artScale > 0)
            {
                native = (local - origin) / artScale;
                if (new Rect(0, 0, Orphan3Compositor.ReferenceWidth, Orphan3Compositor.ReferenceHeight).Contains(native))
                    space = "Room";
                else native = local;
            }
            PointerDebugOverlay.Draw(mouse, native, space, new Rect(0, 0, panelWidth, panelHeight));
        }
    }
}
