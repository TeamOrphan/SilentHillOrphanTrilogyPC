using System;
using System.Linq;

namespace SilentHillPort.Orphan3
{
    // Puzzle coordinates are independent of the corridor camera. All three
    // paper fragments can move and rotate within the native puzzle canvas.
    public sealed class Orphan3PuzzleState
    {
        public static readonly int[] PearlOrder = { 71, 69, 68, 70 };
        public static readonly int[] Capacities = { 8, 5, 3 };
        // Frame 1 is the reference orientation: upper-left square and right rectangle.
        // Coordinates estimated from the aligned original artwork in the user's screenshot.
        private static readonly int[][] SquareEnds = { new[] {79,52}, new[] {53,79} };
        private static readonly int[][] RectangleEnds = { new[] {0,52}, new[] {0,108} };
        private static readonly int[][] SquareCorners = { new[] {60,60}, new[] {60,60} };
        private static readonly int[][] RectangleCorners = { new[] {20,60}, new[] {20,101} };
        public Action<string[]> AudioHook;
        private void Sound(params string[] keys) => AudioHook?.Invoke(keys);
        public int Mode { get; private set; }
        public int[] X { get; } = new int[3];
        public int[] Y { get; } = new int[3];
        public int[] Rotations { get; } = new int[3];
        public int[] Layers { get; } = new int[3];
        public int[] Digits { get; } = new int[3];
        public int DigitIndex { get; private set; }
        public int[] Vessels { get; } = new int[3];
        public int[] Sockets { get; } = new int[4];
        public int MinuteOfDay { get; private set; }
        public int Selected = -1;
        public int SelectedPearl = -1;
        public string Feedback = "";

        public void Reset(int mode)
        {
            Mode = mode;
            Array.Copy(new[] {20,20,140}, X, 3);
            Array.Copy(new[] {100,208,64}, Y, 3);
            Array.Copy(new[] {3,2,3}, Rotations, 3);
            Array.Copy(new[] {0,1,2}, Layers, 3);
            for (int i = 0; i < 3; i++) Digits[i] = -1;
            DigitIndex = 0;
            Array.Copy(new[] {8,0,0}, Vessels, 3);
            for (int i = 0; i < 4; i++) Sockets[i] = -1;
            MinuteOfDay = 0;
            Selected = SelectedPearl = -1;
            Feedback = "";
        }

        public int Width(int piece) => piece == 2 && Rotations[piece] % 2 == 0 ? 161 : 80;
        public int Height(int piece) => piece == 2 && Rotations[piece] % 2 != 0 ? 161 : 80;
        public int HitPaper(int x, int y)
        {
            int hit = -1;
            for (int i = 0; i < 3; i++)
                if (x >= X[i] && x < X[i] + Width(i) && y >= Y[i] && y < Y[i] + Height(i) && (hit < 0 || Layers[i] > Layers[hit])) hit = i;
            return hit;
        }
        public void PickPaper(int piece)
        {
            if (piece < 0 || piece > 2) return;
            int old = Layers[piece];
            for (int i = 0; i < 3; i++) if (Layers[i] > old) Layers[i]--;
            Layers[piece] = 2;
            Selected = piece;
            Sound("puzzle.paper.pickup");
        }
        public void MovePaper(int x, int y)
        {
            if (Selected < 0 || Selected > 2) return;
            X[Selected] = Math.Max(0, Math.Min(240 - Width(Selected), x));
            Y[Selected] = Math.Max(0, Math.Min(320 - Height(Selected), y));
        }
        public void Rotate(int piece)
        {
            if (piece < 0 || piece > 2) return;
            Rotations[piece] = (Rotations[piece] + 1) % 4;
            Sound("puzzle.paper.rotate");
            X[piece] = Math.Min(X[piece],240 - Width(piece));
            Y[piece] = Math.Min(Y[piece],320 - Height(piece));
        }
        public const int PaperConnectionTolerance = 12;
        public const int PaperLayoutTolerance = 10;

        public struct PaperConnectionPoint
        {
            public int Piece;
            public int Endpoint;
            public int X;
            public int Y;
            public bool Obstructed;
            // Kept for the diagnostic API; this is the intended partner, not an arbitrary nearest point.
            public int NearestIndex;
            public int DistanceX;
            public int DistanceY;
            public bool Connected => NearestIndex >= 0 &&
                DistanceX <= PaperConnectionTolerance && DistanceY <= PaperConnectionTolerance;
        }

        // Atlas frames rotate counterclockwise. Rotate native pixel positions,
        // including the long fragment's asymmetric 80 x 161 dimensions.
        private static (int X, int Y) RotatePoint(int x, int y, int width, int height, int turns)
        {
            for (int i = 0; i < turns; i++)
            {
                int oldX = x;
                x = y;
                y = width - 1 - oldX;
                int oldWidth = width;
                width = height;
                height = oldWidth;
            }
            return (x, y);
        }

        private (int X, int Y) PaperPoint(int piece, int endpoint, bool corner)
        {
            int[] local = piece == 2
                ? (corner ? RectangleCorners : RectangleEnds)[endpoint]
                : (corner ? SquareCorners : SquareEnds)[endpoint];
            var point = RotatePoint(local[0], local[1], 80, piece == 2 ? 161 : 80,
                (Rotations[piece] + 3) % 4);
            return (X[piece] + point.X, Y[piece] + point.Y);
        }

        // Rotate the reference rectangles as a whole, then express each square's
        // expected position relative to the long fragment. No absolute anchor is used.
        private static (int X, int Y) LayoutOrigin(int x, int y, int width, int height, int turns)
        {
            int canvasWidth = 160, canvasHeight = 161;
            for (int i = 0; i < turns; i++)
            {
                int oldX = x;
                x = y;
                y = canvasWidth - oldX - width;
                int oldWidth = width;
                width = height;
                height = oldWidth;
                int oldCanvasWidth = canvasWidth;
                canvasWidth = canvasHeight;
                canvasHeight = oldCanvasWidth;
            }
            return (x, y);
        }

        private int LayoutError(int upper, int lower)
        {
            int turns = (Rotations[2] + 3) % 4;
            if (Rotations[upper] != (1 + turns) % 4 || Rotations[lower] != (2 + turns) % 4)
                return int.MaxValue;
            return LayoutPositionError(upper, lower, turns);
        }

        private int LayoutPositionError(int upper, int lower, int turns)
        {
            var anchor = LayoutOrigin(80, 0, 80, 161, turns);
            var a = LayoutOrigin(0, 0, 80, 80, turns);
            var b = LayoutOrigin(0, 80, 80, 80, turns);
            int ax = Math.Abs(X[upper] - X[2] - (a.X - anchor.X));
            int ay = Math.Abs(Y[upper] - Y[2] - (a.Y - anchor.Y));
            int bx = Math.Abs(X[lower] - X[2] - (b.X - anchor.X));
            int by = Math.Abs(Y[lower] - Y[2] - (b.Y - anchor.Y));
            return Math.Max(Math.Max(ax, ay), Math.Max(bx, by));
        }

        private int UpperSquare()
        {
            int first = LayoutError(0, 1);
            int second = LayoutError(1, 0);
            if (first != second) return first < second ? 0 : 1;
            int turns = (Rotations[2] + 3) % 4;
            return LayoutPositionError(0, 1, turns) <= LayoutPositionError(1, 0, turns) ? 0 : 1;
        }

        public PaperConnectionPoint[] PaperConnections()
        {
            var points = new PaperConnectionPoint[6];
            for (int piece = 0; piece < 3; piece++)
            {
                for (int endpoint = 0; endpoint < 2; endpoint++)
                {
                    var point = PaperPoint(piece, endpoint, false);
                    var corner = PaperPoint(piece, endpoint, true);
                    points[piece * 2 + endpoint] = new PaperConnectionPoint
                    {
                        Piece = piece,
                        Endpoint = endpoint,
                        X = point.X,
                        Y = point.Y,
                        // A tiny overlap at the seam is allowed, but the central circles must be visible.
                        Obstructed = HitPaper(corner.X, corner.Y) != piece,
                        NearestIndex = -1
                    };
                }
            }
            int upper = UpperSquare() * 2;
            int lower = (1 - upper / 2) * 2;
            int[] partners = new int[6];
            partners[upper] = 4;
            partners[4] = upper;
            partners[upper + 1] = lower;
            partners[lower] = upper + 1;
            partners[lower + 1] = 5;
            partners[5] = lower + 1;
            for (int i = 0; i < points.Length; i++)
            {
                var point = points[i];
                var other = points[partners[i]];
                point.NearestIndex = partners[i];
                point.DistanceX = Math.Abs(point.X - other.X);
                point.DistanceY = Math.Abs(point.Y - other.Y);
                points[i] = point;
            }
            return points;
        }

        public (int X, int Y)[] PaperCorners()
        {
            int upper = UpperSquare();
            return new[] { PaperPoint(upper, 0, true), PaperPoint(2, 0, true),
                PaperPoint(2, 1, true), PaperPoint(1 - upper, 0, true) };
        }

        private bool CentralSquareMatches()
        {
            var corners = PaperCorners();
            int turns = (Rotations[2] + 3) % 4;
            for (int i = 0; i < 4; i++)
            {
                int next = (i + 1) % 4;
                int dx = corners[next].X - corners[i].X;
                int dy = corners[next].Y - corners[i].Y;
                // Undo the overall rotation on the edge vector (not a pixel coordinate).
                for (int rotation = 0; rotation < turns; rotation++)
                {
                    int oldX = dx;
                    dx = -dy;
                    dy = oldX;
                }
                int expectedX = i == 0 ? 40 : i == 2 ? -40 : 0;
                int expectedY = i == 1 ? 41 : i == 3 ? -41 : 0;
                if (Math.Abs(dx - expectedX) > PaperConnectionTolerance ||
                    Math.Abs(dy - expectedY) > PaperConnectionTolerance) return false;
            }
            return true;
        }

        public bool PaperSolved()
        {
            int upper = UpperSquare();
            if (LayoutError(upper, 1 - upper) > PaperLayoutTolerance || !CentralSquareMatches()) return false;
            foreach (var point in PaperConnections())
            {
                if (point.Obstructed || !point.Connected) return false;
            }
            return true;
        }
        public void AdjustClock(int minutes)
        {
            MinuteOfDay = ((MinuteOfDay + minutes) % 720 + 720) % 720;
            if (minutes != 0) Sound(minutes > 0 ? "puzzle.clock.step.forward" : "puzzle.clock.step.back", "puzzle.clock.tick");
        }
        public int ClockHourGroup => (MinuteOfDay / 60 * 3 + (MinuteOfDay % 60) / 15) % 36;
        public int ClockMinuteGroup => MinuteOfDay % 60 / 5;
        public void EnterDigit(int digit)
        {
            if (digit < 0 || digit > 9) return;
            Digits[DigitIndex] = digit;
            DigitIndex = (DigitIndex + 1) % 3;
            Sound("puzzle.strongbox.key." + digit, "puzzle.strongbox.key");
        }
        public void DeleteDigit()
        {
            if (Digits.All(d => d < 0)) return;
            for (int i = 1; i <= Digits.Length; i++)
            {
                int index = (DigitIndex + Digits.Length - i) % Digits.Length;
                if (Digits[index] < 0) continue;
                Digits[index] = -1;
                DigitIndex = index;
                return;
            }
        }
        public void Pour(int from, int to)
        {
            if (from < 0 || from >= 3 || to < 0 || to >= 3 || from == to) return;
            int amount = Math.Min(Vessels[from], Capacities[to] - Vessels[to]);
            Vessels[from] -= amount;
            Vessels[to] += amount;
            if (amount > 0) Sound("puzzle.sand.pour." + Capacities[from] + "." + Capacities[to], "puzzle.sand.pour");
        }
        public void PlacePearl(int slot, int item)
        {
            if (slot < 0 || slot >= 4 || Sockets[slot] >= 0 || !PearlOrder.Contains(item) || Sockets.Contains(item)) return;
            Sockets[slot] = item;
            Sound("puzzle.pearl.place." + item + "." + slot, "puzzle.pearl.place");
        }
        public bool IsSolved
        {
            get
            {
                switch (Mode)
                {
                    case 2: return PaperSolved();
                    case 3: return ClockHourGroup == 12 && ClockMinuteGroup == 9;
                    case 4: return Digits.SequenceEqual(new[] {0,0,1});
                    case 5: return Selected >= 0 && Selected < 3 && Vessels[Selected] == 4 && Vessels.Sum() == 8;
                    case 6: return Sockets.SequenceEqual(PearlOrder);
                    default: return false;
                }
            }
        }
    }
}
