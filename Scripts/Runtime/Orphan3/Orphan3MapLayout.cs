using System;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    /// <summary>Map tiles are animation slots, not sprite frame indices.</summary>
    public static class Orphan3MapLayout
    {
        public const int Descriptor = 0x010001b1;
        public const int CellWidth = 34;
        public const int CellHeight = 35;

        // Candidate order witnessed in the supplied GameMidlet resource-reference
        // audit. R()V indexes slots 0–27, with 12–14 dispatched separately.
        // Validate the decoded animation contents before using the bank.
        private static readonly int[] AnimationSlots =
        {
            0x9c, 0x9d, 0x9b, 0x9e, 0x94, 0x95, 0x96, 0x97,
            0x99, 0x9a, 0x9f, 0xaa, -1, -1, -1, 0xa8,
            0xa9, 0x98, 0xa1, 0xa4, 0xa7, 0xa0, 0xa2, 0xa3,
            0xa5, 0xa6, 0x92, 0x93
        };

        public static int AnimationId(int code)
        {
            return code >= 0 && code < AnimationSlots.Length && AnimationSlots[code] >= 0
                ? 0x01000000 | AnimationSlots[code] : -1;
        }

        public static bool MatchesReferenceOrder(int[] references)
        {
            if (references == null) return false;
            return references.Where(i => i >= 0x01000092 && i <= 0x010000aa).Distinct()
                .SequenceEqual(AnimationSlots.Where(i => i >= 0).Select(i => 0x01000000 | i));
        }

        public static bool IsStair(int code) => code >= 12 && code <= 14;
        public static int UnderStair(int code) => code == 13 ? 23 : 22;
        // The original first-floor stair tile has an east wall even though
        // both cells are occupied. This is map art only, not a movement rule.
        public static bool HasInteriorWall(int floor, int area, int face)
            => floor == 1 && area == 27 && face == 2;

        public static bool IsRoom(int area) => area >= 0 && area < 26;
        public static bool IsOccupied(int area, int code) => area >= 0 || code >= 0;
        // The active event is a room-cell ID, whereas Area is the retained corridor anchor.
        public static int PlayerCell(Orphan3GameState state) => state.EventActive ? state.Event : state.Area;

        public static bool TryPlayerPosition(Orphan3ClassTables tables, Orphan3GameState state,
            out int floor, out int row, out int column, out bool corridorFallback)
        {
            // Resolve the room and floor in one operation. Prefer the actual
            // event room; never search for sentinel -1 (empty map cells).
            int preferred = state.Layout >= 1 && state.Layout <= 3 ? state.Layout : 1;
            foreach (int id in state.EventActive ? new[] {state.Event,state.Area} : new[] {state.Area})
            {
                if (id < 0) continue;
                foreach (int candidate in new[] {preferred,WrapFloor(preferred,1),WrapFloor(preferred,2)})
                {
                    string key = candidate == 1 ? "b" : candidate == 2 ? "c" : "d";
                    if (Orphan3Exploration.TryLocate(tables.Matrix("k." + key + ".[[B"),id,out row,out column))
                    {
                        floor = candidate;
                        corridorFallback = state.EventActive && id != state.Event;
                        return true;
                    }
                }
            }
            floor=preferred;
            row=column=-1;
            corridorFallback=false;
            return false;
        }

        public static int PlayerFloor(Orphan3ClassTables tables, Orphan3GameState state)
        {
            TryPlayerPosition(tables,state,out int floor,out _,out _,out _);
            return floor;
        }

        // i8.png points down; native facing 0/1/2/3 means left/up/right/down.
        public static int MarkerRotation(int facing) => ((facing + 1) % 4) * 90;

        public static bool ShowInBag(int item) => item >= 0 && item != 121;
        public static int WrapFloor(int floor, int delta) => ((floor - 1 + delta + 3) % 3) + 1;

        // Known glyphs from the first-floor reference and atlas frame audit.
        // Unverified room glyphs are intentionally omitted in the fallback.
        public static int FallbackGlyph(int code)
        {
            switch (code)
            {
                case 0: case 1: case 2: case 3: return 1;
                case 5: return 3;
                case 6: return 6;
                case 7: return 2;
                case 10: return 4;
                case 11: return 5;
                case 17: return 17;
                default: return -1;
            }
        }

        public static int RoomDoor(int[][] navigation, int[][] primary, int row, int column)
        {
            // Direction of the door as seen from inside the map room cell.
            for (int face = 0; face < 4; face++)
            {
                int[] direction = Orphan3Exploration.FacingVector(face);
                int r = row + direction[1], c = column + direction[0];
                if (r < 0 || r >= navigation.Length || c < 0 || c >= navigation[r].Length) continue;
                int adjacent = navigation[r][c] - 26;
                if (adjacent >= 0 && adjacent < primary.Length && primary[adjacent][(face + 2) % 4] >= 0)
                    return face;
            }
            return -1;
        }
    }
}
