using System;
using System.IO;
using MeltySynth;
using UnityEngine;

namespace SilentHillPort.Unity
{
    internal static class TrilogySoundFont
    {
        private const string Preference = "SilentHillPort.General.SoundFont";
        public static string CustomPath => PlayerPrefs.GetString(Preference, "");
        public static string DefaultPath => Path.Combine(Application.streamingAssetsPath, "Audio", "TimGM6mb.sf2");

        public static bool TrySet(string input, out string message)
        {
            try
            {
                string path = Path.GetFullPath(input.Trim().Trim('"'));
                if (!string.Equals(Path.GetExtension(path), ".sf2", StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("Choose an SF2 SoundFont file.");
                if (!File.Exists(path)) throw new FileNotFoundException("SoundFont file not found.");
                // Parse before changing the saved preference. A failed selection retains the old one.
                new SoundFont(path);
                PlayerPrefs.SetString(Preference, path);
                PlayerPrefs.Save();
                message = "Custom SoundFont saved: " + Path.GetFileName(path);
                return true;
            }
            catch (Exception ex)
            {
                message = "SoundFont not changed: " + ex.Message;
                return false;
            }
        }

        public static void Reset()
        {
            PlayerPrefs.DeleteKey(Preference);
            PlayerPrefs.Save();
        }

        public static SoundFont Load(Action<string> log)
        {
            string custom = CustomPath;
            if (!string.IsNullOrEmpty(custom))
            {
                try
                {
                    var selected = new SoundFont(custom);
                    log?.Invoke("AUDIO custom SoundFont loaded: " + custom);
                    return selected;
                }
                catch (Exception ex)
                {
                    log?.Invoke("AUDIO custom SoundFont failed; using default: " + ex.Message);
                    Debug.LogWarning("Custom SoundFont unavailable; using default: " + ex.Message);
                }
            }
            try
            {
                var standard = new SoundFont(DefaultPath);
                log?.Invoke("AUDIO SoundFont loaded: " + DefaultPath);
                return standard;
            }
            catch (Exception ex)
            {
                log?.Invoke("AUDIO default SoundFont failed: " + ex.Message);
                Debug.LogWarning("MIDI unavailable: " + ex.Message);
                return null;
            }
        }
    }
}
