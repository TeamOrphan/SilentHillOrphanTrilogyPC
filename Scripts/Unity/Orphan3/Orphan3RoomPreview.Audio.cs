using System;
using System.IO;
using UnityEngine;
using SilentHillPort.Orphan3;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private GameAudio sessionAudio;
        private const string AudioPrefix = "SilentHillPort.sh3.";
        private bool audioObserved, wasTitle, wasBag, wasMap, wasSelector, wasPause, wasOptions, wasCombat, wasEventTen;
        private int wasFloor, wasIndex, wasPuzzle, wasNarrative = -1, wasSequence = -1;
        private long wasMessage = -1;
        private bool wasDialogue, bossDialogueCue;
        private float masterAudioVolume;
        private float lastScroll, nextScrollCue, nextSettingCue;
        private string hoveredAudioButton;
        private int hoverFrame = -1;

        private void AudioLog(string message)
        {
            try { File.AppendAllText(Path.Combine(runtime.LogDirectory, "audio.txt"), message + Environment.NewLine); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        private void InitializeSessionAudio()
        {
            sessionAudio = gameObject.AddComponent<GameAudio>();
            sessionAudio.InitializeOrphan3(runtime.DataRoot, AudioLog);
            sessionAudio.Replacements = TrilogyPreferences.AudioPreference(2);
            masterAudioVolume = Mathf.Clamp01(PlayerPrefs.GetFloat(AudioPrefix + "Volume", 1));
            AudioListener.volume = masterAudioVolume;
            Screen.fullScreen = PlayerPrefs.GetInt(AudioPrefix + "Fullscreen", Screen.fullScreen ? 1 : 0) != 0;
            sessionAudio.MusicVolume = PlayerPrefs.GetFloat(AudioPrefix + "Music", 1);
            sessionAudio.EffectsVolume = PlayerPrefs.GetFloat(AudioPrefix + "Effects", 1);
            sessionAudio.AmbienceVolume = PlayerPrefs.GetFloat(AudioPrefix + "Ambience", 1);
            sessionAudio.VoiceVolume = PlayerPrefs.GetFloat(AudioPrefix + "Voice", 1);
            sessionAudio.VoiceEnabled = PlayerPrefs.GetInt(AudioPrefix + "VoiceEnabled", 1) != 0;
            Play.AudioHook = sessionAudio.Hook;
            Play.Puzzle.AudioHook = sessionAudio.Hook;
            Play.Combat.AudioHook = sessionAudio.Hook;
            Play.NativeAudioCue = PlayNativeCue;
            sessionAudio.PreloadMusic();
        }

        private void AudioUi(params string[] keys) => sessionAudio?.UIHook(keys);

        private void PlayNativeCue(int action)
        {
            // Research checkpoint 015: verified action-to-resource mapping.
            switch (action)
            {
                case 0: sessionAudio?.NativeCue("01000233", false, false, "ui.sound.enabled"); break;
                case 1: sessionAudio?.NativeCue("01000235", false, false, "combat.gunshot"); break;
                case 2: sessionAudio?.NativeCue("01000236", false, false, "combat.shotgun"); break;
                case 3: sessionAudio?.NativeCue("01000237", true, false, "ambience.event.10"); break;
                case 4: sessionAudio?.NativeCue("01000238", false, false, "combat.stick.swing", "combat.pipe.swing"); break;
                case 5: sessionAudio?.NativeCue("01000239", false, false, "cutscene.cue.5"); break;
                case 6: sessionAudio?.NativeCue("0100023a", false, false, "monster.move." + Combat.EventId, "monster.move"); break;
                case 7: sessionAudio?.NativeCue("0100023c", true, true, "combat.buildup"); break;
                case 8: sessionAudio?.NativeCue("0100023b", false, true, "music.boss"); break;
                case 9: sessionAudio?.NativeCue("01000234", false, false, "nav.exit.sting"); break;
            }
        }

        private void ResetAudioObservation()
        {
            audioObserved = false;
            wasNarrative = wasSequence = -1;
            wasMessage = -1;
            wasDialogue = false;
            bossDialogueCue = false;
            hoveredAudioButton = null;
            hoverFrame = -1;
        }

        private void ObserveButtonAudio(Rect bounds, GUIContent content, bool clicked)
        {
            if (diagnostics || sessionAudio == null || !GUI.enabled) return;
            if (clicked) AudioUi("ui.select");
            if (Event.current.type != EventType.Repaint || !bounds.Contains(Event.current.mousePosition)) return;
            string key = GUIUtility.GUIToScreenPoint(bounds.position) + ":" + content.text + ":" + content.tooltip;
            if (hoveredAudioButton != key || Time.frameCount - hoverFrame > 1) AudioUi("ui.hover");
            hoveredAudioButton = key;
            hoverFrame = Time.frameCount;
        }

        private void LateUpdate()
        {
            if (runtime == null || sessionAudio == null) return;
            var s = runtime.State;
            sessionAudio.SetPaused(!title && (pauseOpen || selectorOptionsOpen || diagnostics));
            sessionAudio.CombatRadio(!title && Combat.Active && !Combat.Dead);
            sessionAudio.World(title ? "menu" : WorldPresentationState.FromOrphan3(s.World), title ? "0100023b" : null);
            bool eventTen = !title && s.EventActive && s.Event == 10 && !Combat.Active;
            if (eventTen && (!audioObserved || !wasEventTen)) PlayNativeCue(3);
            else if (audioObserved && wasEventTen && !eventTen && !Combat.Active) sessionAudio.StopNativeCue("01000237");
            bool bossDialogue = !title && Combat.Active && Combat.Category == 4 && narrative >= 0;
            if (bossDialogue && !bossDialogueCue) PlayNativeCue(8);
            else if (!bossDialogue && bossDialogueCue) sessionAudio.StopNativeCue("0100023b");
            bossDialogueCue = bossDialogue;
            if (!audioObserved && title) AudioUi("ui.menu.open");
            if (audioObserved)
            {
                if (title != wasTitle && title) AudioUi("ui.menu.open");
                if (inventoryOpen != wasBag) AudioUi(inventoryOpen ? "ui.inventory.open" : "ui.inventory.close");
                if (mapOpen != wasMap) AudioUi(mapOpen ? "ui.map.open" : "ui.map.close", "ui.map");
                if (mapOpen && wasMap && mapFloor != wasFloor) AudioUi("ui.map.floor." + mapFloor, "ui.map");
                if (inventoryOpen && wasBag && inventoryIndex != wasIndex)
                    AudioUi(inventoryIndex / 16 != wasIndex / 16 ? "ui.inventory.page" : "ui.inventory.select");
                if (selectorOpen != wasSelector) AudioUi(selectorOpen ? "ui.interaction.open" : "ui.interaction.close");
                if (pauseOpen != wasPause) AudioUi(pauseOpen ? "ui.pause.open" : "ui.pause.close");
                if (selectorOptionsOpen != wasOptions) AudioUi(selectorOptionsOpen ? "ui.options.open" : "ui.options.close");
                if (s.PendingMode != wasPuzzle)
                {
                    if (wasPuzzle > 0) AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(wasPuzzle) + ".close", "puzzle.close");
                    if (s.PendingMode > 0) AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(s.PendingMode) + ".open", "puzzle.open");
                }
                if (wasCombat && !Combat.Active && !title) AudioUi("combat.exit");
            }
            bool speaking = !title && (narrative >= 0 || HasMessage);
            if (speaking)
            {
                if (narrative >= 0 && (wasNarrative < 0 || sequenceId != wasSequence))
                    AudioUi("cutscene.start." + sequenceId, "cutscene.start");
                if (narrative >= 0 && (narrative != wasNarrative || sequenceId != wasSequence))
                    AudioUi("cutscene.line." + sequenceId + "." + narrative, "cutscene.line");
                if (!wasDialogue) AudioUi("dialogue.open");
                int line = narrative >= 0 ? sequence[narrative][sequence[narrative].Length - 1] : Play.Messages.LocalizationIndex;
                if (!wasDialogue || narrative != wasNarrative || (narrative >= 0 && sequenceId != wasSequence) ||
                    (narrative < 0 && Play.Messages.Revision != wasMessage))
                    sessionAudio.LocalizationAudio(runtime.Localization.Language, line);
                if (wasDialogue && Mathf.Abs(messageScroll.y - lastScroll) > .1f && Time.unscaledTime >= nextScrollCue)
                {
                    AudioUi("dialogue.scroll");
                    nextScrollCue = Time.unscaledTime + .15f;
                }
            }
            else if (wasDialogue) { sessionAudio.StopVoice(); AudioUi("dialogue.close"); }
            audioObserved = true;
            wasTitle = title; wasBag = inventoryOpen; wasMap = mapOpen; wasSelector = selectorOpen;
            wasPause = pauseOpen; wasOptions = selectorOptionsOpen; wasCombat = Combat.Active; wasEventTen = eventTen;
            wasFloor = mapFloor; wasIndex = inventoryIndex; wasPuzzle = s.PendingMode;
            wasDialogue = speaking; wasNarrative = narrative; wasSequence = sequenceId; wasMessage = Play.Messages.Revision;
            lastScroll = messageScroll.y;
        }

        private void AudioSlider(float width, float y, string label, string key, float value, Action<float> apply)
        {
            GUI.Label(new Rect(30, y, width - 60, 18), label + ": " + Mathf.RoundToInt(value * 100) + "%", PanelText(12));
            float next = GUI.HorizontalSlider(new Rect(34, y + 18, width - 68, 16), value, 0, 1);
            if (Mathf.Approximately(value, next)) return;
            apply(next);
            PlayerPrefs.SetFloat(AudioPrefix + key, next);
            PlayerPrefs.Save();
            if (Time.unscaledTime >= nextSettingCue)
            {
                AudioUi("ui.slider.change." + key, "ui.slider.change");
                nextSettingCue = Time.unscaledTime + .15f;
            }
        }
    }
}
