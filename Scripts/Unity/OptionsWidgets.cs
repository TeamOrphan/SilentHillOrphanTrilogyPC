using System;
using UnityEngine;

namespace SilentHillPort.Unity
{
    internal static class OptionsWidgets
    {
        public static string Prefix(int game) => new[] { "SHO.", "SHO2.", "SilentHillPort.sh3." }[game];
        public static string OnOff(bool value) => value ? "On" : "Off";
        public static float Slider(Rect r, string text, float value, float min, float max, GUIStyle label)
        {
            GUI.Label(new Rect(r.x, r.y, r.width*.54f, r.height), text, label);
            return PCGamepadInput.Slider(new Rect(r.x+r.width*.55f,r.y+3,r.width*.45f,r.height-3), value,min,max);
        }
        public static void PreferenceVolume(Rect r, int game, string key, GUIStyle label)
        {
            string pref = Prefix(game) + key;
            float value = PlayerPrefs.GetFloat(pref,1);
            float next = Slider(r,VolumeLabel(key)+" "+Mathf.RoundToInt(value*100)+"%",value,0,1,label);
            if (!Mathf.Approximately(value,next)) { PlayerPrefs.SetFloat(pref,next); PlayerPrefs.Save(); }
        }
        private const string SharedAudioPrefix = "SilentHillPort.General.Audio.";

        public static string VolumeLabel(string key)
        {
            switch (key)
            {
                case "Volume": return "Master Volume";
                case "Music": return "Music Volume";
                case "Effects": return "Sound Effects";
                case "Ambience": return "Ambience Volume";
                case "Voice": return "Voice Volume";
                default: return key;
            }
        }

        public static float LauncherVolume(string key) => PlayerPrefs.GetFloat(SharedAudioPrefix + key, 1f);
        public static bool LauncherReplacement => PlayerPrefs.GetInt(SharedAudioPrefix + "EnhancedAudio", PlayerPrefs.GetInt(SharedAudioPrefix + "AudioReplacement", 1)) != 0 && PlayerPrefs.GetInt(SharedAudioPrefix + "AudioReplacement", 1) != 0;

        public static void TrilogyVolume(Rect r, string key, GUIStyle label)
        {
            float first = PlayerPrefs.GetFloat(Prefix(0) + key, 1f);
            float second = PlayerPrefs.GetFloat(Prefix(1) + key, 1f);
            float third = PlayerPrefs.GetFloat(Prefix(2) + key, 1f);
            bool mixed = !Mathf.Approximately(first, second) || !Mathf.Approximately(first, third);
            float value = Mathf.Clamp01((first + second + third) / 3f);
            float next = Slider(r, VolumeLabel(key) + (mixed ? " (Mixed) " : " ") + Mathf.RoundToInt(value * 100) + "%", value, 0f, 1f, label);
            if (Mathf.Approximately(value, next)) return;
            for (int game = 0; game < 3; game++) PlayerPrefs.SetFloat(Prefix(game) + key, next);
            PlayerPrefs.SetFloat(SharedAudioPrefix + key, next);
            PlayerPrefs.Save();
        }

        public static string TrilogyToggleState(string key)
        {
            int enabled = 0, eligible = 0;
            for (int game = 0; game < 3; game++)
            {
                if (key == "AudioReplacement" && !TrilogyPreferences.EnhancedAudio(game)) continue;
                eligible++;
                bool value = key == "EnhancedAudio" ? TrilogyPreferences.EnhancedAudio(game) : PlayerPrefs.GetInt(Prefix(game) + key, 1) != 0;
                if (value) enabled++;
            }
            return enabled == 0 ? "Off" : enabled == eligible ? "On" : "Mixed";
        }

        public static void ToggleTrilogy(string key)
        {
            int value = TrilogyToggleState(key) == "On" ? 0 : 1;
            for (int game = 0; game < 3; game++)
            {
                if (key == "AudioReplacement") TrilogyPreferences.SetAudioReplacement(game, value != 0);
                else PlayerPrefs.SetInt(Prefix(game) + key, value);
            }
            PlayerPrefs.SetInt(SharedAudioPrefix + key, value);
            PlayerPrefs.Save();
        }

        public static void Timing(Rect r, Func<Rect,string,bool> button, GUIStyle label)
        {
            float row = r.height/9f;
            Rect R(int i) => new Rect(r.x,r.y+i*row,r.width,row-2);
            if (button(R(0), "Critical Timing Style: " + CriticalTimingVisual.Name)) CriticalTimingVisual.Cycle();
            int next = 1;
            if (CriticalTimingVisual.Mode == 1)
            {
                if (button(R(next++), "Radial Zone: " + (CriticalTimingVisual.Red ? "Red" : "Green"))) CriticalTimingVisual.ToggleColor();
                Float(R(next++), "Radial Scale", "RadialScale", 1, .5f, 2, label);
                if (button(R(next++), "Radial Direction: " + (CriticalTimingVisual.Get("Reverse", 0) > 0 ? "Counterclockwise" : "Clockwise")))
                    CriticalTimingVisual.Set("Reverse", CriticalTimingVisual.Get("Reverse", 0) > 0 ? 0 : 1);
            }
            else if (CriticalTimingVisual.Mode == 2)
            {
                Float(R(next++), "Ring Scale", "RingScale", 1, .5f, 2, label);
                Float(R(next++), "Ring Thickness", "RingThickness", 1, .5f, 3, label);
                if (button(R(next++), "Ring Color: " + (CriticalTimingVisual.Get("RingRed", 0) > 0 ? "Red" : "Green")))
                    CriticalTimingVisual.Set("RingRed", CriticalTimingVisual.Get("RingRed", 0) > 0 ? 0 : 1);
            }
            if (CriticalTimingVisual.Mode != 0)
            {
                Float(R(next++), "Offset X", "OffsetX", 0, -32, 32, label);
                Float(R(next), "Offset Y", "OffsetY", 0, -32, 32, label);
            }
        }
        private static void Float(Rect r,string label,string key,float fallback,float min,float max,GUIStyle style)
        {
            float value = CriticalTimingVisual.Get(key,fallback);
            float next = Slider(r,label+" "+value.ToString("0.0"),value,min,max,style);
            if (!Mathf.Approximately(next,value)) CriticalTimingVisual.Set(key,next);
        }
        public static void Resolution(Rect r, Func<Rect,string,bool> button)
        {
            var available = Screen.resolutions;
            if (button(r, "Resolution: " + Screen.width + " x " + Screen.height) && available.Length > 0)
            {
                var distinct = new System.Collections.Generic.List<Vector2Int>();
                foreach (var resolution in available)
                {
                    var size = new Vector2Int(resolution.width,resolution.height);
                    if (!distinct.Contains(size)) distinct.Add(size);
                }
                int current = distinct.IndexOf(new Vector2Int(Screen.width,Screen.height));
                var next = distinct[(current+1)%distinct.Count];
                Screen.SetResolution(next.x,next.y,Screen.fullScreen);
            }
        }
        public static void SoundFont(Rect r, Func<Rect,string,bool> button, GUIStyle label, ref string input, ref string message, Action<string> hook = null)
        {
            float row = r.height/4f;
            GUI.Label(new Rect(r.x,r.y,r.width,row),"Shared SoundFont (.sf2; next launch)",label);
            input = GUI.TextField(new Rect(r.x,r.y+row,r.width,row-2),input ?? TrilogySoundFont.CustomPath);
            if (button(new Rect(r.x,r.y+row*2,r.width*.49f,row-2),"Load SF2"))
            { bool success = TrilogySoundFont.TrySet(input,out message); hook?.Invoke(success ? "ui.soundfont.change" : "ui.soundfont.fail"); }
            if (button(new Rect(r.x+r.width*.51f,r.y+row*2,r.width*.49f,row-2),"Use Default"))
            { TrilogySoundFont.Reset(); input = ""; message = "Default restored."; hook?.Invoke("ui.soundfont.reset"); }
            GUI.Label(new Rect(r.x,r.y+row*3,r.width,row),message ?? "Paste the local SF2 path above.",label);
        }
    }
}
