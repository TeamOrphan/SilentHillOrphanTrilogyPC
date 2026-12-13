using System;

namespace SilentHillPort.Core
{
    /// <summary>Two-click timing adapter for the legacy combat controllers. Clocks use game milliseconds.</summary>
    public sealed class CriticalHitTiming
    {
        public float DurationMilliseconds { get; set; } = 1000f;
        public float WindowEnd { get; set; } = .75f;
        public bool Active { get; private set; }
        public int X { get; private set; }
        public int Y { get; private set; }
        private long started;
        private bool readySound;
        private float Duration => Math.Max(100f, DurationMilliseconds);
        private float End => Math.Max(.51f, Math.Min(1f, WindowEnd));
        public float VisualWindowEnd => End;
        public float Progress(long now) => Active ? Math.Max(0f, (now - started) / Duration) : 0f;
        public bool Aligned(long now) => Active && Progress(now) >= .5f && Progress(now) <= End;
        public float Separation(long now) => Math.Max(0f, 64f * (1f - 2f * Progress(now)));

        public void Reset()
        {
            Active = false;
            readySound = false;
        }

        // First focused click starts alignment, the second resolves a normal or critical shot.
        // On expiry, resolve a normal shot only if the pointer is still on a valid target.
        // The legacy runtimes freeze the combat pose and supply the selected aim point.
        // This controller only evaluates timing; the caller owns the pending attack.
        public bool Filter(long now, bool available, bool focused, bool click, int x, int y,
            Action<string> sound, out bool critical)
        {
            critical = false;
            if (!available)
            {
                if (Active) sound?.Invoke("combat.aim.cancel");
                Reset();
                return false;
            }
            if (!Active)
            {
                if (!click) return false;
                if (!focused) return true;
                Active = true;
                started = now;
                X = x;
                Y = y;
                readySound = false;
                sound?.Invoke("combat.aim.start");
                return false;
            }
            if (focused)
            {
                X = x;
                Y = y;
            }
            float progress = Progress(now);
            if (!readySound && Aligned(now))
            {
                readySound = true;
                sound?.Invoke("combat.timing.ready");
            }
            if (!click && progress <= End) return false;
            critical = focused && Aligned(now);
            sound?.Invoke(critical ? "combat.timing.critical" : progress > End ? "combat.timing.late" : "combat.timing.early");
            Reset();
            return click || focused;
        }
    }
}
