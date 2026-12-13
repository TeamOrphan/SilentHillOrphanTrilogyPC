using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private const string PaperDebugKey = "SHO.Orphan3.PaperConnectionDebug";
        private static bool PaperConnectionDebugEnabled => PlayerPrefs.GetInt(PaperDebugKey, 0) != 0;

        private static void SetPaperConnectionDebug(bool enabled)
        {
            PlayerPrefs.SetInt(PaperDebugKey, enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        private static string PointId(Orphan3PuzzleState.PaperConnectionPoint point)
        {
            return (point.Piece + 1) + (point.Endpoint == 0 ? "A" : "B");
        }

        private static Color ConnectionColor(Orphan3PuzzleState.PaperConnectionPoint point)
        {
            if (point.Obstructed) return Color.yellow;
            return point.Connected ? Color.green : Color.red;
        }

        private static void PaperDebugLine(Vector2 a, Vector2 b, Color color)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
            GUI.color = color;
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, i / (float)steps);
                GUI.DrawTexture(new Rect(p.x - .5f, p.y - .5f, 1, 1), Texture2D.whiteTexture);
            }
        }

        private void DrawPaperConnectionDebug(Orphan3PuzzleState puzzle)
        {
            if (!PaperConnectionDebugEnabled || Event.current.type != EventType.Repaint) return;
            var points = puzzle.PaperConnections();
            Color previous = GUI.color;
            try
            {
                // Draw the three intended joins, including incorrect gaps.
                for (int i = 0; i < points.Length; i++)
                {
                    var point = points[i];
                    if (point.NearestIndex < 0) continue;
                    var other = points[point.NearestIndex];
                    if (point.NearestIndex < i && other.NearestIndex == i) continue;
                    Color ink = point.Obstructed || other.Obstructed ? Color.yellow :
                        point.Connected ? Color.green : Color.red;
                    PaperDebugLine(PuzzleRect(point.X, point.Y, 0, 0).position,
                        PuzzleRect(other.X, other.Y, 0, 0).position, ink);
                }

                // These four small cyan crosses mark the printed circle centers.
                foreach (var corner in puzzle.PaperCorners())
                {
                    Vector2 center = PuzzleRect(corner.X, corner.Y, 0, 0).position;
                    PaperDebugLine(center - new Vector2(2, 0), center + new Vector2(2, 0), Color.cyan);
                    PaperDebugLine(center - new Vector2(0, 2), center + new Vector2(0, 2), Color.cyan);
                }

                var style = new GUIStyle(GUI.skin.label) { fontSize = 6, padding = new RectOffset(2, 2, 0, 0) };
                for (int i = 0; i < points.Length; i++)
                {
                    var point = points[i];
                    Vector2 center = PuzzleRect(point.X, point.Y, 0, 0).position;
                    Color ink = ConnectionColor(point);
                    GUI.color = Color.black;
                    GUI.DrawTexture(new Rect(center.x - 3, center.y - 3, 6, 6), Texture2D.whiteTexture);
                    GUI.color = ink;
                    GUI.DrawTexture(new Rect(center.x - 2, center.y - 2, 4, 4), Texture2D.whiteTexture);

                    // Show the actual intended pairing and both seam distances.
                    string target = point.NearestIndex >= 0 ? PointId(points[point.NearestIndex]) : "?";
                    var content = new GUIContent(PointId(point) + ">" + target + "  " + point.DistanceX + "," + point.DistanceY);
                    Vector2 size = style.CalcSize(content);
                    Rect canvas = PuzzleRect(0, 0, 240, 320);
                    float x = Mathf.Clamp(center.x + 4, canvas.xMin, Mathf.Max(canvas.xMin, canvas.xMax - size.x));
                    float y = Mathf.Clamp(center.y + (point.Endpoint == 0 ? -size.y - 2 : 3), canvas.yMin, Mathf.Max(canvas.yMin, canvas.yMax - size.y));
                    var label = new Rect(x, y, size.x, size.y);
                    GUI.color = Color.black;
                    GUI.DrawTexture(label, Texture2D.whiteTexture);
                    GUI.color = Color.white;
                    style.normal.textColor = ink;
                    GUI.Label(label, content, style);
                }
            }
            finally { GUI.color = previous; }
        }
    }
}
