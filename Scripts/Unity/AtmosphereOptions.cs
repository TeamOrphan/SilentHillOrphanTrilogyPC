using System;
using System.Collections.Generic;
using SilentHillPort.Core;
using UnityEngine;

namespace SilentHillPort.Unity
{
    internal static class AtmosphereOptions
    {
        private static readonly Dictionary<string, AtmosphereCatalog> Catalogs = new Dictionary<string, AtmosphereCatalog>();
        public static void Reload() => Catalogs.Clear();
        private static string Key(int game, string suffix) => OptionsWidgets.Prefix(game) + "Atmosphere." + suffix;
        public static AtmosphereCatalog Catalog(string root, int game)
        {
            string cacheKey = root + "|" + game;
            if (!Catalogs.TryGetValue(cacheKey, out var catalog))
            {
                catalog = AtmosphereCatalog.Load(root, new[] { "sh", "sh2", "sh3" }[game], Debug.LogWarning);
                Catalogs.Add(cacheKey, catalog);
            }
            return catalog;
        }
        public static AtmospherePreset Preset(string root, int game, bool other)
        {
            return Catalog(root, game).Find(other, PlayerPrefs.GetString(Key(game, other ? "Otherworld" : "NormalWorld"), "Original"));
        }
        public static float Strength(int game) => Mathf.Clamp01(PlayerPrefs.GetFloat(Key(game, "Strength"), 1f));
        public static bool CombatGrainEnabled(int game) => PlayerPrefs.GetInt(Key(game, "CombatGrain"), 0) != 0;
        public static bool RadioEnabled(int game) => PlayerPrefs.GetInt(Key(game, "Radio"), 0) != 0;
        public static float RadioVolume(int game) => Mathf.Clamp01(PlayerPrefs.GetFloat(Key(game, "RadioVolume"), .35f));

        public static void ApplyPreset(int game, bool enhanced)
        {
            // Both presets preserve existing atmosphere choices. Enhanced does not
            // opt a fresh profile into post-processing; these effects are opt-in.
            if (!enhanced) return;
            if (!PlayerPrefs.HasKey(Key(game, "NormalWorld"))) PlayerPrefs.SetString(Key(game, "NormalWorld"), "Original");
            if (!PlayerPrefs.HasKey(Key(game, "Otherworld"))) PlayerPrefs.SetString(Key(game, "Otherworld"), "Original");
        }

        public static AtmospherePreset Cycle(string root, int game, bool other, int direction = 1)
        {
            var list = Catalog(root, game).World(other);
            var current = Preset(root, game, other);
            if (!TrilogyPreferences.EnhancedGraphics(game)) return current;
            int index = list.IndexOf(current);
            var next = list[(index + (direction < 0 ? -1 : 1) + list.Count) % list.Count];
            PlayerPrefs.SetString(Key(game, other ? "Otherworld" : "NormalWorld"), next.Id);
            PlayerPrefs.Save();
            return next;
        }

        public static void Display(Rect bounds, string root, int game, Func<Rect, string, bool> button, GUIStyle label)
        {
            float row = Mathf.Min(36, bounds.height / 5);
            Rect R(int i) => new Rect(bounds.x, bounds.y + i * row, bounds.width, row - 3);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && TrilogyPreferences.EnhancedGraphics(game);
            if (button(R(0), "Normal World: " + Preset(root, game, false).Name)) Cycle(root, game, false);
            if (button(R(1), "Otherworld: " + Preset(root, game, true).Name)) Cycle(root, game, true);
            GUI.enabled = GUI.enabled && (Preset(root, game, false).Id != "Original" || Preset(root, game, true).Id != "Original");
            float value = Strength(game);
            float next = OptionsWidgets.Slider(R(2), "Effect Strength " + Mathf.RoundToInt(value * 100) + "%", value, 0, 1, label);
            if (!Mathf.Approximately(value, next)) { PlayerPrefs.SetFloat(Key(game, "Strength"), next); PlayerPrefs.Save(); }
            GUI.enabled = enabled && TrilogyPreferences.EnhancedGraphics(game);
            if (button(R(3), "Combat Film Grain: " + OptionsWidgets.OnOff(CombatGrainEnabled(game)))) TrilogyPreferences.Toggle(Key(game, "CombatGrain"), 0);
            if (button(R(4), "Reload Effect Profiles")) Reload();
            GUI.enabled = enabled;
        }

        public static void Radio(Rect bounds, int game, Func<Rect, string, bool> button, GUIStyle label)
        {
            float row = Mathf.Min(36, bounds.height / 3);
            Rect R(int i) => new Rect(bounds.x, bounds.y + i * row, bounds.width, row - 3);
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && TrilogyPreferences.EnhancedAudio(game);
            if (button(R(0), "Combat Radio Static: " + OptionsWidgets.OnOff(RadioEnabled(game)))) TrilogyPreferences.Toggle(Key(game, "Radio"), 0);
            GUI.enabled = GUI.enabled && RadioEnabled(game);
            float value = RadioVolume(game);
            float next = OptionsWidgets.Slider(R(1), "Radio Volume " + Mathf.RoundToInt(value * 100) + "%", value, 0, 1, label);
            if (!Mathf.Approximately(value, next)) { PlayerPrefs.SetFloat(Key(game, "RadioVolume"), next); PlayerPrefs.Save(); }
            GUI.enabled = enabled;
        }
    }
}
