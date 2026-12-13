using System.Linq;
using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private static readonly Color MapPaper = new Color32(231, 226, 191, 255);
        private static readonly Color MapWall = new Color32(138, 134, 125, 255);
        private static readonly Color MapRoom = new Color32(206, 201, 190, 255);

        private void DrawFloorPlan(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), MapPaper);
            var state = runtime.State;
            string key = mapFloor == 1 ? "b" : mapFloor == 2 ? "c" : "d";
            int[][] navigation = runtime.Tables.Matrix("k." + key + ".[[B");
            int[][] tiles = TryNativeMapGrid(key);
            bool sameShape = tiles != null && tiles.Length == navigation.Length && tiles.Select(r => r.Length).SequenceEqual(navigation.Select(r => r.Length));
            if (!sameShape) tiles = navigation.Select(row => row.Select(area => -1).ToArray()).ToArray();
            int rows = navigation.Length, columns = navigation.Max(row => row.Length);
            float scale = Mathf.Min((w - 24) / (columns * Orphan3MapLayout.CellWidth), (h - 66) / (rows * Orphan3MapLayout.CellHeight));
            float cw = Orphan3MapLayout.CellWidth * scale, ch = Orphan3MapLayout.CellHeight * scale;
            float x = (w - columns * cw) / 2, y = 30 + (h - 66 - rows * ch) / 2;
            if (Event.current.type == EventType.Repaint)
            {
                DrawTopologyMap(navigation, tiles, x, y, cw, ch, scale);

                bool found = Orphan3MapLayout.TryPlayerPosition(runtime.Tables,state,out int playerFloor,out int row,out int column,out bool fallback);
                if (found && mapFloor == playerFloor)
                {
                    var center = new Vector2(x + (column + .5f) * cw, y + (row + .5f) * ch);
                    DrawPlayerMapMarker(center, Mathf.Min(10f,cw*.42f),state.Facing);
                }
                AuditMapMarker(found,playerFloor,row,column,fallback);

            }
            int previous = Orphan3MapLayout.WrapFloor(mapFloor, -1), next = Orphan3MapLayout.WrapFloor(mapFloor, 1);
            if (FlatButton(new Rect(8, 5, 98, 22), "< " + runtime.Localization.Resolve(489 + previous))) mapFloor = previous;
            if (FlatButton(new Rect(w - 106, 5, 98, 22), runtime.Localization.Resolve(489 + next) + " >")) mapFloor = next;
            var label = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
            label = FixedInk(label, Color.black);
            GUI.Label(new Rect(0, h - 31, w, 24), runtime.Localization.Resolve(489 + mapFloor), label);
            if (FlatButton(new Rect(w - 58, h - 29, 52, 23), "X")) mapOpen = false;
        }

        private void DrawTopologyMap(int[][] navigation, int[][] tiles, float x, float y, float cw, float ch, float scale)
        {
            int[][] primary = runtime.Tables.Matrix("k.a.[[S");
            float line = Mathf.Max(1, 2 * scale);
            bool Occupied(int r, int c) => r >= 0 && r < navigation.Length && c >= 0 && c < navigation[r].Length && Orphan3MapLayout.IsOccupied(navigation[r][c], tiles[r][c]);
            // First fill the room interiors, then draw all walls and door gaps.
            for (int r = 0; r < navigation.Length; r++)
                for (int c = 0; c < navigation[r].Length; c++)
                    if (Orphan3MapLayout.IsRoom(navigation[r][c]))
                        Fill(new Rect(x + c * cw, y + r * ch, cw, ch), MapRoom);
            for (int r = 0; r < navigation.Length; r++)
                for (int c = 0; c < navigation[r].Length; c++)
                {
                    if (!Occupied(r, c)) continue;
                    var cell = new Rect(x + c * cw, y + r * ch, cw, ch);
                    bool room = Orphan3MapLayout.IsRoom(navigation[r][c]);
                    int door = room ? Orphan3MapLayout.RoomDoor(navigation, primary, r, c) : -1;
                    for (int face = 0; face < 4; face++)
                    {
                        int[] d = Orphan3Exploration.FacingVector(face);
                        if (room || Orphan3MapLayout.HasInteriorWall(mapFloor, navigation[r][c], face) ||
                            !Occupied(r + d[1], c + d[0]))
                            DrawMapWall(cell, face, line, room && face == door);
                    }
                    if (room)
                    {
                        int glyph = Orphan3MapLayout.FallbackGlyph(tiles[r][c]);
                        if (glyph >= 0)
                            TryDrawFrame(new[] { Orphan3MapLayout.Descriptor, glyph }, new Rect(cell.center.x - 7 * scale, cell.center.y - 6 * scale, 14 * scale, 12 * scale));
                    }
                    else if (Orphan3MapLayout.IsStair(tiles[r][c])) DrawStairGlyph(cell, tiles[r][c] != 13);
                }
        }

        private static void DrawMapWall(Rect cell, int face, float line, bool gap)
        {
            bool vertical = face == 0 || face == 2;
            float start = vertical ? cell.y : cell.x, length = vertical ? cell.height : cell.width;
            float edge = face == 0 ? cell.x : face == 2 ? cell.xMax - line : face == 1 ? cell.y : cell.yMax - line;
            void Segment(float from, float size)
            {
                Fill(vertical ? new Rect(edge, start + from, line, size) : new Rect(start + from, edge, size, line), MapWall);
            }
            if (!gap) Segment(0, length);
            else
            {
                Segment(0, length * .37f);
                Segment(length * .63f, length * .37f);
            }
        }

        private static void DrawStairGlyph(Rect cell, bool up)
        {
            float unit = Mathf.Min(cell.width, cell.height) / 9;
            float x = cell.center.x - 2.5f * unit, y = cell.center.y + 2 * unit;
            for (int i = 0; i < 4; i++)
            {
                int step = up ? i : 3 - i;
                Fill(new Rect(x + i * unit, y - step * unit, unit + .1f, (step + 1) * unit), MapWall);
            }
        }
    }
}
