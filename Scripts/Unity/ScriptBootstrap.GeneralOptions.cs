using System;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        private bool generalOptionsOpen;
        private int generalPage, generalGame;
        private int generalOptionIndex, generalButtonCount, generalDrawIndex, generalConfirmFrame = -1;
        private readonly AdvancedAudioMenu generalMixer = new AdvancedAudioMenu();
        private string soundFontInput, soundFontMessage, generalMessage;
        private bool SoundFontTextFocused => generalOptionsOpen && GUIUtility.keyboardControl != 0 && (generalPage == 4 || generalPage == 5);

        private void OpenGeneralOptions()
        {
            generalOptionsOpen = true; generalPage = 0; generalGame = 0; generalOptionIndex = 0;
            soundFontInput = TrilogySoundFont.CustomPath; soundFontMessage = generalMessage = null;
            LauncherHook("ui.options.open");
        }

        private void GeneralBack()
        {
            if (generalPage == 4) { if (generalMixer.Back()) SetGeneralPage(2); return; }
            if (generalPage == 5 || generalPage == 7) { SetGeneralPage(2); return; }
            if (generalPage == 6) { SetGeneralPage(1); return; }
            if (generalPage == 8) { SetGeneralPage(3); return; }
            if (generalPage != 0) { SetGeneralPage(0); return; }
            generalOptionsOpen = false; LauncherHook("ui.options.close");
        }
        private bool generalClearFocus;
        private void SetGeneralPage(int page)
        {
            generalPage = page; generalOptionIndex = 0; generalConfirmFrame = -1;
            generalClearFocus = true;
        }
        private void HandleGeneralOptionsInput(PCKeyboardInput keys)
        {
            if (keys.Escape) { GeneralBack(); return; }
            if (SoundFontTextFocused) return;
            if (keys.Direction >= 0)
                generalOptionIndex = Mathf.Clamp(generalOptionIndex + (keys.Direction == 0 || keys.Direction == 3 ? -1 : 1),0,Mathf.Max(0,generalButtonCount-1));
            else if (keys.Home || keys.End) generalOptionIndex = keys.Home ? 0 : Mathf.Max(0,generalButtonCount-1);
            else if (keys.Confirm || keys.Continue) generalConfirmFrame = Time.frameCount;
        }
        private bool GeneralButton(Rect r,string text)
        {
            Color old = GUI.color;
            bool repaint = Event.current.type == EventType.Repaint;
            int index = GUI.enabled ? generalDrawIndex++ : -1;
            if (!PCGamepadInput.Active && index == generalOptionIndex) GUI.color = new Color(1f,.76f,.43f);
            bool clicked = LauncherButton(r,text);
            GUI.color = old;
            if (!clicked && repaint && GUI.enabled && index == generalOptionIndex && generalConfirmFrame == Time.frameCount)
            { clicked = true; generalConfirmFrame = -1; }
            if (clicked)
            {
                if (text.StartsWith("Interaction Interface:") || text.StartsWith("Dialogue Style:")) LauncherHook("ui.interface.change", "ui.select");
                else if (text.Contains(":")) LauncherHook("ui.setting.change", "ui.select");
                else LauncherHook("ui.select");
            }
            return clicked;
        }
        private static bool AnyEnhancedGraphics() => TrilogyPreferences.EnhancedGraphics(0) || TrilogyPreferences.EnhancedGraphics(1) || TrilogyPreferences.EnhancedGraphics(2);
        private static bool AnyEnhancedAudio() => TrilogyPreferences.EnhancedAudio(0) || TrilogyPreferences.EnhancedAudio(1) || TrilogyPreferences.EnhancedAudio(2);
        private static bool AnyReplacementAudio() => TrilogyPreferences.Audio(0) || TrilogyPreferences.Audio(1) || TrilogyPreferences.Audio(2);
        private static int NextEnabledGame(int current, Func<int, bool> enabled)
        {
            for (int i = 1; i <= 3; i++) if (enabled((current + i) % 3)) return (current + i) % 3;
            return current;
        }

        private void DrawGeneralOptions()
        {
            if (generalClearFocus) { GUI.FocusControl(""); GUIUtility.keyboardControl=0; generalClearFocus=false; }
            const float width = 720, height = 570;
            Matrix4x4 previous = GUI.matrix;
            GUI.matrix = FrontEndMatrix(width,height);
            generalDrawIndex = 0;
            int page = generalPage;
            try
            {
                string[] headings = { "General Options", "Display Options", "Audio Options", "Gameplay Options", "Advanced Audio Options", "Shared SoundFont", "Post-Processing", "Combat Radio Static", "Controller Settings" };
                LauncherPanel(new Rect(0,0,width,height),headings[page]);
                var label = new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 14 };
                label.normal.textColor = Color.black;
                Rect Row(float y) => new Rect(22,y,width-44,33);
                if (page == 0)
                {
                    if (GeneralButton(Row(68),"Display Options")) SetGeneralPage(1);
                    if (GeneralButton(Row(120),"Audio Options")) SetGeneralPage(2);
                    if (GeneralButton(Row(172),"Gameplay Options")) SetGeneralPage(3);
                }
                else if (page == 1)
                {
                    if (GeneralButton(Row(42),"Fullscreen: " + OptionsWidgets.OnOff(Screen.fullScreen)))
                    {
                        Screen.fullScreen = !Screen.fullScreen;
                        for (int g=0;g<3;g++) PlayerPrefs.SetInt(OptionsWidgets.Prefix(g)+"Fullscreen",Screen.fullScreen?1:0);
                        PlayerPrefs.Save();
                    }
                    OptionsWidgets.Resolution(Row(82),GeneralButton);
                    if (GeneralButton(Row(122),"Interaction Interface: " + new[] { "Game-Specific", "Orphan 1/2", "Orphan 3", "Mixed" }[TrilogyPreferences.InteractionStyle < 0 ? 3 : TrilogyPreferences.InteractionStyle])) TrilogyPreferences.ApplyInteractionStyle((TrilogyPreferences.InteractionStyle+1)%3);
                    if (GeneralButton(Row(162),"Dialogue Style: " + (TrilogyPreferences.Notebook?"Orphan 3":"Game-Specific"))) TrilogyPreferences.Toggle(TrilogyPreferences.NotebookKey,0);
                    for (int g = 0; g < 3; g++)
                    {
                        float y = 210 + 40 * g;
                        if (GeneralButton(new Rect(22,y,330,33), "Orphan " + (g+1) + " Enhanced Graphics: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedGraphics(g)))) TrilogyPreferences.ToggleGraphicsMaster(g);
                        bool enabled = GUI.enabled;
                        GUI.enabled = enabled && TrilogyPreferences.EnhancedGraphics(g);
                        if (GeneralButton(new Rect(366,y,332,33), "Replacement Graphics: " + OptionsWidgets.OnOff(TrilogyPreferences.GraphicsPreference(g)))) TrilogyPreferences.ToggleGraphicsReplacement(g);
                        GUI.enabled = enabled;
                    }
                    if (GeneralButton(Row(342), "Orphan 1 Map Layout: " + ExpandedOrphanMap.LayoutName)) ExpandedOrphanMap.Toggle();
                    bool graphicsEnabled = GUI.enabled;
                    GUI.enabled = graphicsEnabled && AnyEnhancedGraphics();
                    if (GeneralButton(Row(382), "Post-Processing Settings"))
                    {
                        if (!TrilogyPreferences.EnhancedGraphics(generalGame)) generalGame = NextEnabledGame(generalGame, TrilogyPreferences.EnhancedGraphics);
                        SetGeneralPage(6);
                    }
                    GUI.enabled = graphicsEnabled;
                    if (GeneralButton(Row(422), "Interface Palette: " + InterfacePalette.Name)) InterfacePalette.Cycle();
                    LauncherLabel(new Rect(22, 463, width-44, 48),"Borrowed interface graphics require the corresponding original game. Some changes apply on next launch.",label);
                }
                else if (page == 2)
                {
                    LauncherLabel(Row(42), "Changes apply to all three games. Mixed values reflect per-game overrides.", label);
                    string[] keys = { "Volume", "Music", "Effects", "Ambience", "Voice" };
                    for (int i = 0; i < keys.Length; i++)
                        OptionsWidgets.TrilogyVolume(Row(79 + i * 31), keys[i], label);
                    if (GeneralButton(Row(242), "Enhanced Audio: " + OptionsWidgets.TrilogyToggleState("EnhancedAudio"))) OptionsWidgets.ToggleTrilogy("EnhancedAudio");
                    bool audioEnabled = GUI.enabled;
                    GUI.enabled = audioEnabled && AnyEnhancedAudio();
                    if (GeneralButton(Row(280), "Replacement Audio: " + OptionsWidgets.TrilogyToggleState("AudioReplacement"))) OptionsWidgets.ToggleTrilogy("AudioReplacement");
                    GUI.enabled = audioEnabled;
                    ApplyLauncherAudioPreferences();
                    if (GeneralButton(new Rect(22,318,330,33), "Voice Playback: " + OptionsWidgets.TrilogyToggleState("VoiceEnabled"))) OptionsWidgets.ToggleTrilogy("VoiceEnabled");
                    if (GeneralButton(new Rect(366,318,332,33), "Shared SoundFont")) SetGeneralPage(5);
                    GUI.enabled = audioEnabled && AnyReplacementAudio();
                    if (GeneralButton(new Rect(22,356,330,33), "Advanced Audio Mixer"))
                    {
                        if (!TrilogyPreferences.Audio(generalGame)) generalGame = NextEnabledGame(generalGame, TrilogyPreferences.Audio);
                        generalMixer.Begin(GameDataRoot, generalGame, launcherAudio);
                        SetGeneralPage(4);
                    }
                    GUI.enabled = audioEnabled && AnyEnhancedAudio();
                    if (GeneralButton(new Rect(366,356,332,33), "Radio Static Settings"))
                    {
                        if (!TrilogyPreferences.EnhancedAudio(generalGame)) generalGame = NextEnabledGame(generalGame, TrilogyPreferences.EnhancedAudio);
                        SetGeneralPage(7);
                    }
                    GUI.enabled = audioEnabled && AnyReplacementAudio();
                    if (GeneralButton(Row(394), "Refresh All Installed Audio Maps"))
                    {
                        int added = 0, refreshed = 0;
                        var failures = new System.Collections.Generic.List<string>();
                        for (int game = 0; game < 3; game++)
                        {
                            if (!OriginalGameAvailability.IsInstalled(GameDataRoot, (OriginalGame)game)) continue;
                            try
                            {
                                added += AudioHookRegistry.Refresh(GameDataRoot, game, Debug.Log);
                                refreshed++;
                            }
                            catch (Exception ex)
                            {
                                failures.Add("Orphan " + (game + 1) + ": " + ex.Message);
                            }
                        }
                        try
                        {
                            added += AudioHookRegistry.RefreshShared(GameDataRoot);
                        }
                        catch (Exception ex)
                        {
                            failures.Add("Shared: " + ex.Message);
                        }
                        launcherAudio?.ReloadMappings();
                        generalMessage = "Refreshed " + refreshed + " game(s) and Shared; added " + added + " entries.";
                        if (failures.Count > 0) generalMessage += " " + string.Join("; ", failures);
                    }
                    GUI.enabled = audioEnabled;
                    LauncherLabel(new Rect(22, 435, width - 44, 75), generalMessage ?? "Refresh preserves existing mappings and gains.", label);
                }
                else if (page == 3)
                {
                    for (int g=0;g<3;g++)
                    {
                        float y=42+g*56;
                        LauncherLabel(new Rect(22,y,210,24),"Orphan "+(g+1)+" — "+TrilogyPreferences.Preset(g),label);
                        if (GeneralButton(new Rect(240,y,140,25),"Classic")) { TrilogyPreferences.ApplyPreset(g,false); AtmosphereOptions.ApplyPreset(g,false); LauncherHook("ui.preset.classic"); }
                        if (GeneralButton(new Rect(390,y,140,25),"Enhanced")) { TrilogyPreferences.ApplyPreset(g,true); AtmosphereOptions.ApplyPreset(g,true); LauncherHook("ui.preset.enhanced"); }
                        if (GeneralButton(new Rect(22,y+26,330,25),"Enhanced Combat: "+OptionsWidgets.OnOff(TrilogyPreferences.Combat(g)))) TrilogyPreferences.Toggle(TrilogyPreferences.CombatKey(g),0);
                        string key=OptionsWidgets.Prefix(g)+"Language";
                        string[] languages={"en","de","es","fr","it","pt"};
                        string current=PlayerPrefs.GetString(key,"en");
                        if (GeneralButton(new Rect(366,y+26,332,25),"Language: "+current)) { PlayerPrefs.SetString(key,languages[(Array.IndexOf(languages,current)+1)%languages.Length]);PlayerPrefs.Save(); }
                    }
                    OptionsWidgets.Timing(new Rect(22,222,width-44,250),GeneralButton,label);
                    if (GeneralButton(Row(475),"Controller Settings")) SetGeneralPage(8);
                }
                else if (page == 8) ControllerOptions.Draw(new Rect(22,45,width-44,230),GeneralButton,label);
                else if (page == 4)
                {
                    if (GeneralButton(Row(36), "Game: Orphan " + (generalGame + 1)))
                    {
                        if (generalMixer.Back())
                        {
                            generalGame = NextEnabledGame(generalGame, TrilogyPreferences.Audio);
                            generalMixer.Begin(GameDataRoot, generalGame, launcherAudio);
                        }
                    }
                    generalMixer.Draw(new Rect(22, 76, width - 44, height - 98), GeneralButton, label);
                    if (!generalMixer.Open) SetGeneralPage(2);
                    return;
                }
                else if (page == 5) OptionsWidgets.SoundFont(new Rect(22,54,width-44,160),GeneralButton,label,ref soundFontInput,ref soundFontMessage,key=>LauncherHook(key));
                else if (page == 6 || page == 7)
                {
                    if (GeneralButton(Row(44), "Game: Orphan " + (generalGame + 1))) generalGame = (generalGame + 1) % 3;
                    if (page == 6) AtmosphereOptions.Display(new Rect(22,90,width-44,270), GameDataRoot, generalGame, GeneralButton, label);
                    else
                    {
                        if (GeneralButton(Row(90), "Enhanced Audio: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedAudio(generalGame)))) TrilogyPreferences.ToggleAudioMaster(generalGame);
                        AtmosphereOptions.Radio(new Rect(22,134,width-44,160), generalGame, GeneralButton, label);
                    }
                }
                if (GeneralButton(Row(522),"Back")) GeneralBack();
            }
            finally
            {
                if (Event.current.type == EventType.Repaint && page==generalPage) generalButtonCount=generalDrawIndex;
                GUI.matrix=previous;
            }
        }
    }
}
