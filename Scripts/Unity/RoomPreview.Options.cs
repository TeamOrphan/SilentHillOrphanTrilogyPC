using UnityEngine;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private int optionPage;
        private readonly AdvancedAudioMenu replacementMixer = new AdvancedAudioMenu();
        private string optionFontInput, optionFontMessage;
        private int OptionGame => gameRuntime.IsSequel ? 1 : 0;

        private bool optionClearFocus;
        private void SetOptionPage(int page)
        {
            optionPage = page;
            audioOptions = page == 2 || page == 4 || page == 5;
            optionClearFocus = true;
        }
        private void BackOptions()
        {
            if (optionPage == 4) { if (replacementMixer.Back()) SetOptionPage(2); return; }
            if (optionPage == 5) { SetOptionPage(2); return; }
            if (optionPage == 6) { SetOptionPage(3); return; }
            if (optionPage == 7) { SetOptionPage(1); return; }
            if (optionPage == 8) { SetOptionPage(2); return; }
            if (optionPage == 9) { SetOptionPage(3); return; }
            SavePreferences();
            if (optionPage != 0) { SetOptionPage(0); return; }
            optionsOpen = false;
        }
        private void ApplyLocalPreset(bool enhanced)
        {
            TrilogyPreferences.ApplyPreset(OptionGame,enhanced);
            AtmosphereOptions.ApplyPreset(OptionGame, enhanced);
            ApplyEnhancedCombatSettings(runtime);
            audioPlayer.Replacements = TrilogyPreferences.AudioPreference(OptionGame);
            audioPlayer.Stop();
            SavePreferences();
            audioPlayer.UIHook(enhanced ? "ui.preset.enhanced" : "ui.preset.classic");
        }
        private void DrawOptions()
        {
            if (optionClearFocus) { GUI.FocusControl(""); GUIUtility.keyboardControl=0; optionClearFocus=false; }
            if (controlsOpen) { DrawControls(); return; }
            int page = optionPage;
            string[] headings = { "Options", "Display Options", "Audio Options", "Gameplay Options", "Advanced Audio Options", "Shared SoundFont", "Critical Timing Visuals", "Post-Processing", "Combat Radio", "Controller Settings" };
            MenuPanel(headings[page]);
            var label = dialogueSkin.Text(runtime.State);
            Rect Row(int i) => new Rect(28, 43 + i * (page == 1 ? 19 : 23), 200, page == 1 ? 17 : 21);
            if (page == 0)
            {
                if (ActionButton(Row(0), "Display Options")) SetOptionPage(1);
                if (ActionButton(Row(1), "Audio Options")) SetOptionPage(2);
                if (ActionButton(Row(2), "Gameplay Options")) SetOptionPage(3);
                if (ActionButton(Row(3), T("Reset settings")))
                {
                    masterVolume=audioPlayer.MusicVolume=audioPlayer.AmbienceVolume=audioPlayer.EffectsVolume=audioPlayer.VoiceVolume=1;
                    audioPlayer.VoiceEnabled=true;
                    if(!audioPlayer.Replacements){audioPlayer.Replacements=true;audioPlayer.Stop();audioPlayer.PreloadMusic();}
                    PlayerPrefs.SetInt(TrilogyPreferences.EnhancedGraphicsKey(OptionGame), 1);
                    PlayerPrefs.SetInt(TrilogyPreferences.EnhancedAudioKey(OptionGame), 1);
                    PlayerPrefs.SetInt(TrilogyPreferences.AudioKey(OptionGame), 1);
                    audioPlayer.Replacements = true;
                    PlayerPrefs.SetInt(gameRuntime.PreferencePrefix+"Graphics",1);
                    PlayerPrefs.SetInt(BorrowedSelectorPreference,0);
                    if (EnhancedCombatAvailable && !runtime.Combat.Active) { PlayerPrefs.SetInt(EnhancedCombatPreference,0); ApplyEnhancedCombatSettings(runtime); }
                    fullscreen=false;AudioListener.volume=1;Screen.fullScreen=false;SavePreferences();
                }
            }
            else if (page == 1)
            {
                if (ActionButton(Row(0),fullscreen?T("Display: Fullscreen"):T("Display: Windowed")))
                { fullscreen=!fullscreen;Screen.fullScreen=fullscreen;SavePreferences(); }
                OptionsWidgets.Resolution(Row(1),ActionButton);
                if (ActionButton(Row(2), "Enhanced Graphics: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedGraphics(OptionGame)))) TrilogyPreferences.ToggleGraphicsMaster(OptionGame);
                bool oldEnabled = GUI.enabled;
                GUI.enabled = oldEnabled && TrilogyPreferences.EnhancedGraphics(OptionGame);
                if (ActionButton(Row(3), T("Replacement graphics") + ": " + OptionsWidgets.OnOff(TrilogyPreferences.GraphicsPreference(OptionGame)) + " (restart)")) TrilogyPreferences.ToggleGraphicsReplacement(OptionGame);
                if (ActionButton(Row(4), "Post-Processing Settings")) SetOptionPage(7);
                GUI.enabled = oldEnabled;
                DrawBorrowedSelectorOption(Row(5));
                if (ActionButton(Row(6), "Dialogue Style: " + (TrilogyPreferences.Notebook ? "Orphan 3" : "Original") + " (restart)")) TrilogyPreferences.Toggle(TrilogyPreferences.NotebookKey, 0);
                if (!gameRuntime.IsSequel && ActionButton(Row(7), "Map Layout: " + ExpandedOrphanMap.LayoutName)) ExpandedOrphanMap.Toggle();
                // Fit the ninth entry above Back by slightly compacting this page.
                if (ActionButton(Row(gameRuntime.IsSequel ? 7 : 8), "Interface Palette: " + InterfacePalette.Name)) InterfacePalette.Cycle();
            }
            else if (page == 2)
            {
                masterVolume=VolumeRow("Volume: ",masterVolume,42);
                audioPlayer.MusicVolume=VolumeRow("Music",audioPlayer.MusicVolume,61);
                audioPlayer.AmbienceVolume=VolumeRow("Ambience",audioPlayer.AmbienceVolume,80);
                audioPlayer.EffectsVolume=VolumeRow("Effects",audioPlayer.EffectsVolume,99);
                audioPlayer.VoiceVolume=VolumeRow("Voice",audioPlayer.VoiceVolume,118);
                AudioListener.volume=masterVolume;
                if (ActionButton(new Rect(28, 138, 200, 18), "Enhanced Audio: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedAudio(OptionGame))))
                {
                    TrilogyPreferences.ToggleAudioMaster(OptionGame);
                    audioPlayer.Stop();
                }
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && TrilogyPreferences.EnhancedAudio(OptionGame);
                if (ActionButton(new Rect(28, 157, 200, 18), "Replacement Audio: " + OptionsWidgets.OnOff(audioPlayer.ReplacementPreference)))
                {
                    TrilogyPreferences.SetAudioReplacement(OptionGame, !audioPlayer.ReplacementPreference);
                    audioPlayer.Replacements = TrilogyPreferences.AudioPreference(OptionGame);
                    audioPlayer.Stop();
                }
                if (ActionButton(new Rect(28, 176, 98, 18), "Radio Static")) SetOptionPage(8);
                GUI.enabled = enabled && audioPlayer.Replacements;
                if (ActionButton(new Rect(130, 176, 98, 18), "Advanced")) { SavePreferences(); replacementMixer.Begin(resourceRoot, OptionGame, audioPlayer); SetOptionPage(4); }
                GUI.enabled = enabled;
                if (ActionButton(new Rect(28, 195, 98, 18), "Voice: " + OptionsWidgets.OnOff(audioPlayer.VoiceEnabled)))
                { audioPlayer.VoiceEnabled = !audioPlayer.VoiceEnabled; if (!audioPlayer.VoiceEnabled) audioPlayer.StopVoice(); }
                GUI.enabled = enabled;
                if (ActionButton(new Rect(130, 195, 98, 18), "SoundFont")) { optionFontInput = TrilogySoundFont.CustomPath; SetOptionPage(5); }
            }
            else if (page == 3)
            {
                if (ActionButton(Row(0),T("Controls"))) OpenControls();
                if (ActionButton(Row(1),T("Language: ")+LanguageName(lan.Language))) languageOpen=true;
                DrawEnhancedCombatOption(Row(2));
                bool timingEnabled = GUI.enabled;
                GUI.enabled = timingEnabled && TrilogyPreferences.TimingAvailable(OptionGame) && EnhancedCombatAvailable;
                if (ActionButton(Row(3), "Critical Timing Style: " + CriticalTimingVisual.Name)) CriticalTimingVisual.Cycle();
                if (ActionButton(Row(4), "Timing Visual Settings")) SetOptionPage(6);
                GUI.enabled = timingEnabled;
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && !runtime.Combat.Active && !runtime.DeathInProgress;
                if (ActionButton(new Rect(28,158,98,21),"Classic Preset")) ApplyLocalPreset(false);
                if (ActionButton(new Rect(130,158,98,21),"Enhanced Preset")) ApplyLocalPreset(true);
                GUI.enabled = enabled;
                if (ActionButton(new Rect(28,183,200,21), "Controller Settings")) SetOptionPage(9);
            }
            else if (page == 9) ControllerOptions.Draw(new Rect(28,43,200,150),ActionButton,label);
            else if (page == 4)
            {
                replacementMixer.Draw(new Rect(18,40,220,198),ActionButton,label);
                if (!replacementMixer.Open) SetOptionPage(2);
                return;
            }
            else if (page == 5) OptionsWidgets.SoundFont(new Rect(24,45,208,130),ActionButton,label,ref optionFontInput,ref optionFontMessage,key=>audioPlayer?.UIHook(key));
            else if (page == 6 && TrilogyPreferences.TimingAvailable(OptionGame) && EnhancedCombatAvailable)
                OptionsWidgets.Timing(new Rect(25,40,206,172), ActionButton, label);
            else if (page == 7 && TrilogyPreferences.EnhancedGraphics(OptionGame))
                AtmosphereOptions.Display(new Rect(25,40,206,172), resourceRoot, OptionGame, ActionButton, label);
            else if (page == 8 && TrilogyPreferences.EnhancedAudio(OptionGame))
                AtmosphereOptions.Radio(new Rect(25,40,206,172), OptionGame, ActionButton, label);
            if (ActionButton(new Rect(28,216,200,22),T("Back"))) BackOptions();
        }
    }
}
