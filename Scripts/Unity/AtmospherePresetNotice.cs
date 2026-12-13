using UnityEngine;

namespace SilentHillPort.Unity
{
    internal sealed class AtmospherePresetNotice
    {
        private string message;
        private float until;

        public void Cycle(string root, int game, bool other, int direction)
        {
            if (direction == 0 || !TrilogyPreferences.EnhancedGraphics(game)) return;
            var next = AtmosphereOptions.Cycle(root, game, other, direction);
            message = (other ? "Otherworld: " : "Normal World: ") + next.Name;
            until = Time.unscaledTime + 1.8f;
        }

        public void Draw(float width)
        {
            if (Time.unscaledTime >= until || string.IsNullOrEmpty(message)) return;
            InteractionNameLabel.Draw(new Rect(8, 24, width - 16, 20), message, 10, TextAnchor.MiddleCenter);
        }
    }
}
