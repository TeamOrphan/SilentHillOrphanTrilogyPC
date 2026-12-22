using System;
using System.Linq;

namespace SilentHillPort.Core
{
    /// <summary>PC input adapters for original room-object puzzle actions.</summary>
    public static class Orphan2PuzzleControls
    {
        public static bool IsNameplateScript(string id) => id=="7y"||id=="81"||id=="83";

        public static bool IsNameplateControl(RoomRuntime room, RoomObjectState item)
        {
            return item != null && item.Active && item.Eligible &&
                IsNameplateScript(item.Definition.Script) && room.HasSlot(item,32);
        }

        public static bool IsPuzzle(RoomRuntime room)
        {
            // The authored puzzle scenes use named rooms. Recognize the
            // nameplate close-up by its three distinct direct-action owners too.
            return room.RoomId == "lightWaitingRoomDrawing" || (room.RoomId ?? "").IndexOf("puzzle", StringComparison.OrdinalIgnoreCase) >= 0 ||
                new[] { "7y", "81", "83" }.All(id => room.Objects.Any(o =>
                    o.Definition.Script == id && room.HasSlot(o, 32)));
        }

        public static bool TryCut(RoomRuntime room, int direction)
        {
            if (room.RoomId != "puzzleScalpel" || room.Busy || room.Error != null ||
                room.Combat.Active || direction < 0 || direction > 3)
                return false;

            // Up, right, down, left: original direct-action scripts.
            string script = new[] { "ae", "af", "ag", "ah" }[direction];
            var action = room.Objects.FirstOrDefault(o => o.Definition.Script == script &&
                o.Active && o.Eligible && room.HasSlot(o, 32));
            if (action == null) return false;
            room.QueueActivation(action, 32);
            return true;
        }

        public static RoomObjectState FindExit(RoomRuntime room, float width, float height)
        {
            if (!IsPuzzle(room)) return null;
            string script = null;
            switch (room.RoomId)
            {
                case "puzzleCorridor17KeyCode": script = "4h"; break;
                case "puzzleCorridor13KeyCode": script = "bj"; break;
                case "puzzleDrawing": script = "6x"; break;
                case "puzzleScalpel": script = "ad"; break;
            }
            var candidates = room.Objects.Where(o => o.Definition.Type == 2 &&
                room.HasSlot(o, 32) && !(room.RoomId=="puzzleNamePlate" && IsNameplateScript(o.Definition.Script))).ToArray();
            if (script != null)
            {
                var known = candidates.FirstOrDefault(o => o.Definition.Script == script);
                if (known != null) return known;
            }

            // Prefer the original navigation tag; don't infer a destination.
            // Never query a property while the foreground scheduler is busy.
            if (!room.Busy && room.Error == null)
            {
                var tagged = candidates.Where(o => o.Active && o.Eligible && room.HasSlot(o, 30) &&
                    room.Query(o.Definition.Script, 30, null, o) is string tag && tag == "back").ToArray();
                if (tagged.Length == 1) return tagged[0];
                if (tagged.Length > 1) return null;
            }
            // Conservative fallback for a single full-width bottom exit strip.
            var strips = candidates.Where(o => o.Definition.Y + o.Definition.B + 1 >= height - 1 &&
                o.Definition.Y >= height * 0.7f && o.Definition.A + 1 >= width * 0.5f).ToArray();
            return strips.Length == 1 ? strips[0] : null;
        }
    }
}
