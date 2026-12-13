using System;

namespace SilentHillPort.Core
{
    /// <summary>
    /// Provisional wall-to-wall patrol in logical room pixels. The offset is
    /// presentation-only: never modify the shared ROM definition or VM state.
    /// </summary>
    public sealed class Orphan2EnemyMotion
    {
        private double phase;
        private double left;
        private double right;
        private double lastStep = double.NaN;
        private bool configured;

        public double Speed { get; set; } = 30.0;
        public double WallMargin { get; set; } = 40.0;
        public int OffsetX { get; private set; }
        public bool Configured => configured;

        public bool Configure(double bodyLeft, double bodyRight, double roomWidth)
        {
            if (configured)
                return true;
            if (double.IsNaN(bodyLeft) || double.IsNaN(bodyRight) ||
                double.IsInfinity(bodyLeft) || double.IsInfinity(bodyRight) ||
                double.IsNaN(roomWidth) || double.IsInfinity(roomWidth) ||
                bodyRight <= bodyLeft || roomWidth <= 0)
                return false;

            double margin = double.IsNaN(WallMargin) || double.IsInfinity(WallMargin)
                ? 0 : Math.Max(0, WallMargin);
            if (bodyLeft < 0 || bodyRight > roomWidth)
                return false;
            // An authored pose closer to a wall than the preferred margin
            // is allowed to start there without a visible snap.
            left = Math.Min(0, Math.Ceiling(margin - bodyLeft));
            right = Math.Max(0, Math.Floor(roomWidth - margin - bodyRight));
            // Oversized art must not be pushed arbitrarily outside the room.
            if (left > 0 || right < 0 || right <= left)
                return false;

            phase = -left; // Begin at the authored position, heading right.
            configured = true;
            return true;
        }

        public bool Advance(double now)
        {
            if (!configured || double.IsNaN(now) || double.IsInfinity(now))
                return false;
            if (double.IsNaN(lastStep) || now < lastStep)
            {
                lastStep = now;
                return false;
            }

            double elapsed = now - lastStep;
            lastStep = now;
            double span = right - left;
            double speed = Speed;
            if (speed <= 0 || double.IsNaN(speed) || double.IsInfinity(speed))
                return false;

            // Reflect overshoot, even across multiple walls; independent of FPS.
            phase = (phase + (elapsed * speed) % (2 * span)) % (2 * span);
            double position = left + (phase <= span ? phase : 2 * span - phase);
            int next = (int)Math.Round(position, MidpointRounding.AwayFromZero);
            bool changed = next != OffsetX;
            OffsetX = next;
            return changed;
        }

        public void Suspend()
        {
            lastStep = double.NaN;
        }

        public void Reset()
        {
            Suspend();
            configured = false;
            phase = left = right = 0;
            OffsetX = 0;
        }
    }
}
