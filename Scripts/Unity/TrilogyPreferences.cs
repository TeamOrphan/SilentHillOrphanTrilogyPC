using UnityEngine;

namespace SilentHillPort.Unity
{
    // The established title-specific keys remain the source of truth. The
    // front end applies batches of defaults, never re-applies them on launch.
    internal static class TrilogyPreferences
    {
        public const string NotebookKey = "SilentHillPort.General.Orphan3Dialogue";
        public const string EnhancedCombatKey = "SHO.EnhancedCombat";
        private static readonly string[] Prefixes = { "SHO.", "SHO2.", "SilentHillPort.sh3." };

        public static bool Notebook => PlayerPrefs.GetInt(NotebookKey, 0) != 0;
        public static string GraphicsKey(int game) => Prefixes[game] + "Graphics";
        public static string AudioKey(int game) => Prefixes[game] + "AudioReplacement";
        public static string EnhancedGraphicsKey(int game) => Prefixes[game] + "EnhancedGraphics";
        public static string EnhancedAudioKey(int game) => Prefixes[game] + "EnhancedAudio";
        public static bool GraphicsPreference(int game) => PlayerPrefs.GetInt(GraphicsKey(game), 1) != 0;
        public static bool AudioPreference(int game) => PlayerPrefs.GetInt(AudioKey(game), 1) != 0;
        public static bool EnhancedGraphics(int game) => PlayerPrefs.GetInt(EnhancedGraphicsKey(game), GraphicsPreference(game) ? 1 : 0) != 0;
        public static bool EnhancedAudio(int game) => PlayerPrefs.GetInt(EnhancedAudioKey(game), AudioPreference(game) ? 1 : 0) != 0;
        public static bool Graphics(int game) => EnhancedGraphics(game) && GraphicsPreference(game);
        public static bool Audio(int game) => EnhancedAudio(game) && AudioPreference(game);
        public static bool TimingAvailable(int game) => game == 2 || Combat(game);

        public static void ToggleGraphicsMaster(int game)
        {
            bool enabled = EnhancedGraphics(game);
            PlayerPrefs.SetInt(EnhancedGraphicsKey(game), enabled ? 0 : 1);
            PlayerPrefs.Save();
        }

        public static void ToggleAudioMaster(int game)
        {
            bool enabled = EnhancedAudio(game);
            PlayerPrefs.SetInt(EnhancedAudioKey(game), enabled ? 0 : 1);
            PlayerPrefs.Save();
        }

        public static void ToggleGraphicsReplacement(int game)
        {
            if (!EnhancedGraphics(game)) return;
            PlayerPrefs.SetInt(EnhancedGraphicsKey(game), 1);
            Toggle(GraphicsKey(game), 1);
        }

        public static void SetAudioReplacement(int game, bool enabled)
        {
            if (!EnhancedAudio(game)) return;
            PlayerPrefs.SetInt(EnhancedAudioKey(game), 1);
            PlayerPrefs.SetInt(AudioKey(game), enabled ? 1 : 0);
            PlayerPrefs.Save();
        }
        public static bool EnhancedCombat => Combat(0);
        public static string CombatKey(int game) => Prefixes[game] + "EnhancedCombat";
        public static bool Combat(int game) => PlayerPrefs.GetInt(CombatKey(game), 0) != 0;

        public static void Toggle(string key, int defaultValue)
        {
            PlayerPrefs.SetInt(key, PlayerPrefs.GetInt(key, defaultValue) == 0 ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static void ApplyPreset(int game, bool enhanced)
        {
            int value = enhanced ? 1 : 0;
            PlayerPrefs.SetInt(EnhancedGraphicsKey(game), value);
            PlayerPrefs.SetInt(EnhancedAudioKey(game), value);
            if (enhanced)
            {
                PlayerPrefs.SetInt(GraphicsKey(game), 1);
                PlayerPrefs.SetInt(AudioKey(game), 1);
            }
            PlayerPrefs.SetInt(CombatKey(game), value);
            PlayerPrefs.Save();
        }

        public static string Preset(int game)
        {
            bool graphics = Graphics(game), audio = Audio(game);
            bool combat = Combat(game);
            if (!EnhancedGraphics(game) && !EnhancedAudio(game) && !combat) return "Classic";
            if (graphics && audio && combat) return "Enhanced";
            return "Custom";
        }

        public static void ApplyInteractionStyle(int style)
        {
            // Native: 0,0,0; cardinal: 0,0,1; diagonal: 1,1,0.
            PlayerPrefs.SetInt("SHO.Orphan3Selector", style == 2 ? 1 : 0);
            PlayerPrefs.SetInt("SHO2.Orphan3Selector", style == 2 ? 1 : 0);
            PlayerPrefs.SetInt("SilentHillPort.sh3.UseOrphan2Selector", style == 1 ? 1 : 0);
            PlayerPrefs.Save();
        }

        public static int InteractionStyle
        {
            get
            {
                bool one = PlayerPrefs.GetInt("SHO.Orphan3Selector", 0) != 0;
                bool two = PlayerPrefs.GetInt("SHO2.Orphan3Selector", 0) != 0;
                bool three = PlayerPrefs.GetInt("SilentHillPort.sh3.UseOrphan2Selector", 0) != 0;
                if (!one && !two) return three ? 1 : 0;
                if (one && two && !three) return 2;
                return -1; // Independent in-game selections are preserved.
            }
        }
    }
}
