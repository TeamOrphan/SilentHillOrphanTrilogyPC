using System;
using System.Collections.Generic;
using System.Linq;

namespace SilentHillPort.Core
{
    // Pure selection policy shared by the keyboard adapter and headless tests.
    public static class PCKeyboardRules
    {
        // Native slot 30 names select cursor art, never a destination.
        // Accept both bare action tags and cursor resource names.
        public static string SequelNavigationCursor(string tag)
        {
            if (string.IsNullOrEmpty(tag)) return null;
            string key = new string(tag.Where(char.IsLetterOrDigit).ToArray()).ToLowerInvariant();
            if (key.StartsWith("cursor", StringComparison.Ordinal)) key = key.Substring(6);
            switch (key)
            {
                case "back": return "cursorBack";
                case "forward": return "cursorForward";
                case "left": case "forwardleft": return "cursorForwardLeft";
                case "right": case "forwardright": return "cursorForwardRight";
                case "turnback": return "cursorTurnBack";
                case "turnleft": return "cursorTurnLeft";
                case "turnright": return "cursorTurnRight";
                case "elevator": return "cursorElevator";
            }
            // Preserve the authored up/down and left/right distinction.
            string stair = key.Replace("stairs", "").Replace("stair", "");
            switch (stair)
            {
                case "downleft": case "leftdown": return "cursorDownStairsLeft";
                case "downright": case "rightdown": return "cursorDownStairsRight";
                case "upleft": case "leftup": return "cursorUpStairsLeft";
                case "upright": case "rightup": return "cursorUpStairsRight";
                default: return null;
            }
        }

        // Direction order: up, right, down, left. Turns outrank travel only
        // in the sequel corridors. An elevator is not directional travel.
        public static int NavigationRank(string cursor, int direction, bool preferTurns)
        {
            string turn;
            string travel;
            switch (direction)
            {
                case 0: turn = null; travel = "cursorForward"; break;
                case 1: turn = "cursorTurnRight"; travel = "cursorForwardRight"; break;
                case 2: turn = "cursorTurnBack"; travel = "cursorBack"; break;
                case 3: turn = "cursorTurnLeft"; travel = "cursorForwardLeft"; break;
                default: return 0;
            }
            if (cursor == null) return 0;
            if (cursor == turn) return preferTurns ? 2 : 1;
            if (direction == 1 && (cursor == "cursorUpStairsRight" || cursor == "cursorDownStairsRight")) return 1;
            if (direction == 3 && (cursor == "cursorUpStairsLeft" || cursor == "cursorDownStairsLeft")) return 1;
            return cursor == travel ? 1 : 0;
        }

        public static T ChooseNavigation<T>(IEnumerable<T> objects, Func<T, string> cursor,
            int direction, bool preferTurns) where T : class
        {
            int best = 0;
            bool ambiguous = false;
            T chosen = null;
            foreach (T candidate in objects)
            {
                int rank = NavigationRank(cursor(candidate), direction, preferTurns);
                if (rank == 0) continue;
                if (rank > best)
                {
                    best = rank;
                    chosen = candidate;
                    ambiguous = false;
                }
                else if (rank == best) ambiguous = true;
            }
            return ambiguous ? null : chosen;
        }

        // The inventory draws a four-column, three-row page. Preserve selection
        // on an invalid edge rather than jumping into an empty slot.
        public static int InventoryIndex(int current, int count, int direction, int pageDelta)
        {
            if (count <= 0) return 0;
            current = Math.Max(0, Math.Min(count - 1, current));
            if (pageDelta != 0)
            {
                int page = Math.Max(0, Math.Min((count - 1) / 12, current / 12 + pageDelta));
                return Math.Min(count - 1, page * 12 + current % 12);
            }
            int next = current;
            switch (direction)
            {
                case 0: next -= 4; break;
                case 1: if (current % 4 != 3) next++; break;
                case 2: next += 4; break;
                case 3: if (current % 4 != 0) next--; break;
            }
            return next >= 0 && next < count && next / 12 == current / 12 ? next : current;
        }
    }
}
