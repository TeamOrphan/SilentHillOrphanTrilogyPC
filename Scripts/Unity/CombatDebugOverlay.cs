using UnityEngine;
using SilentHillPort.Core;
using System.Globalization;

namespace SilentHillPort.Unity
{
    internal static class CombatDebugOverlay
    {
        private static string Key(int game) => "SHO.CombatDebugText." + game;
        public static bool Enabled(int game) => PlayerPrefs.GetInt(Key(game), 0) != 0;
        public static string ToggleLabel(int game) => "Combat Debug Text: " + (Enabled(game) ? "ON" : "OFF");

        public static void SetEnabled(int game, bool enabled)
        {
            PlayerPrefs.SetInt(Key(game), enabled ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void Toggle(int game) => SetEnabled(game, !Enabled(game));

        public static void Draw(int game, Rect bounds, CombatAttackDebug attack)
        {
            if (!Enabled(game) || attack == null || Event.current.type != EventType.Repaint) return;
            string Value(int? number) => number.HasValue ? number.Value.ToString(CultureInfo.InvariantCulture) : "—";
            Color previous = GUI.color;
            try
            {
                GUI.color = new Color(0f, 0f, 0f, .85f);
                GUI.DrawTexture(bounds, Texture2D.whiteTexture);
                GUI.color = Color.white;
                var heading = new GUIStyle(GUI.skin.label) { fontSize = 10, fontStyle = FontStyle.Bold };
                heading.normal.textColor = attack.Critical && attack.Damage.GetValueOrDefault() > 0
                    ? new Color(1f, .78f, .35f) : Color.white;
                var detail = new GUIStyle(GUI.skin.label) { fontSize = 10 };
                detail.normal.textColor = Color.white;
                string critical = attack.Pending ? "Pending" : attack.Faulted ? "Unknown" :
                    attack.Critical && attack.Damage.GetValueOrDefault() > 0 ? "Yes" :
                    attack.Critical ? "No (Aligned)" : "No";
                string result = attack.Result + "  |  Critical: " + critical;
                GUI.Label(new Rect(bounds.x + 4, bounds.y + 1, bounds.width - 8, 14), result, heading);
                GUI.Label(new Rect(bounds.x + 4, bounds.y + 15, bounds.width - 8, 14),
                    "Damage: " + Value(attack.Damage) + "   |   Multiplier: " +
                    attack.Multiplier.ToString("0.##", CultureInfo.InvariantCulture) + "x", detail);
                GUI.Label(new Rect(bounds.x + 4, bounds.y + 29, bounds.width - 8, 14),
                    "Enemy HP: " + Value(attack.RemainingHealth) + " / " + Value(attack.MaximumHealth), detail);
            }
            finally { GUI.color = previous; }
        }
    }
}
