using System;
using System.IO;
using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        private GameAudio launcherAudio;
        private int launcherHover = -1, launcherHoverFrame = -1;

        private void InitializeLauncherAudio()
        {
            if (launcherAudio != null)
            {
                launcherAudio.Stop();
                Destroy(launcherAudio);
            }
            try
            {
                CreateModCatalog().Apply();
                ControllerPromptAssets.Configure(GameDataRoot);
                launcherAudio = gameObject.AddComponent<GameAudio>();
                launcherAudio.InitializeLauncher(GameDataRoot, message =>
                {
                    try
                    {
                        string directory = Path.Combine(GameDataRoot, "log");
                        Directory.CreateDirectory(directory);
                        File.AppendAllText(Path.Combine(directory, "launcher_audio.txt"), message + Environment.NewLine);
                    }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                });
                ApplyLauncherAudioPreferences();
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Launcher audio unavailable: " + ex.Message);
                if (launcherAudio != null) Destroy(launcherAudio);
                launcherAudio = null;
            }
        }

        private void ApplyLauncherAudioPreferences()
        {
            AudioListener.volume = OptionsWidgets.LauncherVolume("Volume");
            if (launcherAudio == null) return;
            launcherAudio.MusicVolume = OptionsWidgets.LauncherVolume("Music");
            launcherAudio.EffectsVolume = OptionsWidgets.LauncherVolume("Effects");
            launcherAudio.AmbienceVolume = OptionsWidgets.LauncherVolume("Ambience");
            launcherAudio.VoiceVolume = OptionsWidgets.LauncherVolume("Voice");
            launcherAudio.Replacements = OptionsWidgets.LauncherReplacement;
        }

        private void LauncherHook(params string[] keys)
        {
            launcherAudio?.UIHook(keys);
        }

        private void ObserveLauncherHover(Rect rect, int index)
        {
            if (!GUI.enabled || Event.current.type != EventType.Repaint || !rect.Contains(PCGamepadInput.Position)) return;
            if (launcherHover != index || Time.frameCount - launcherHoverFrame > 1)
                LauncherHook("ui.selector.hover", "ui.hover");
            launcherHover = index;
            launcherHoverFrame = Time.frameCount;
        }
    }
}
