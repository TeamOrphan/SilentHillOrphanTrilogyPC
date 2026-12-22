using System;
using System.IO;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private const string SequelSelectorPreference = "SilentHillPort.sh3.UseOrphan2Selector";
        private bool selectorOptionsOpen;
        private bool preferSequelSelector;
        private Texture2D sequelSelectorMenu;
        private Texture2D sequelSelectorSymbols;
        private Texture2D sequelSelectorSelected;
        private Rect sequelMenuRelative;
        private Rect sequelSymbolsRelative;
        private Rect[] sequelHitsRelative;

        private bool SequelSelectorAvailable => sequelSelectorMenu != null &&
            sequelSelectorSymbols != null && sequelSelectorSelected != null && sequelHitsRelative != null;

        private bool UseSequelSelector => preferSequelSelector && SequelSelectorAvailable;

        private void InitializeSequelSelector()
        {
            preferSequelSelector = PlayerPrefs.GetInt(SequelSelectorPreference, 0) != 0;
            var profile = new Orphan2GameRuntime(runtime.DataRoot);
            try
            {
                // Same resolver and game-specific folder as the SH2 renderer.
                sequelSelectorMenu = LoadSequelSelectorTexture(profile, "OMS_menu", out Vector2 menuAnchor);
                sequelSelectorSymbols = LoadSequelSelectorTexture(profile, "OMS_symbols", out Vector2 symbolAnchor);
                sequelSelectorSelected = LoadSequelSelectorTexture(profile, "OMS_selected", out Vector2 selectedAnchor);
                if (sequelSelectorMenu == null || sequelSelectorSymbols == null || sequelSelectorSelected == null)
                {
                    DisposeSequelSelector();
                    return;
                }

                // Prefer the source title's authored highlight geometry.
                // The fallback keeps the top/left/right cardinal layout.
                float w = sequelSelectorMenu.width;
                float h = sequelSelectorMenu.height;
                sequelMenuRelative = CenteredRect(Vector2.zero, w, h);
                sequelSymbolsRelative = CenteredRect(Vector2.zero,
                    sequelSelectorSymbols.width, sequelSelectorSymbols.height);
                float bw = sequelSelectorSelected.width;
                float bh = sequelSelectorSelected.height;
                sequelHitsRelative = new[]
                {
                    CenteredRect(new Vector2(0, -h * .31f), bw, bh),
                    CenteredRect(new Vector2(-w * .30f, 0), bw, bh),
                    CenteredRect(new Vector2(w * .30f, 0), bw, bh)
                };

                // Decode only the UI geometry; never create an SH2 room runtime
                // or execute a script in the SH3 session.
                foreach (string id in new[] { "control", "control2" })
                {
                    string path = ResourceResolver.Resolve(runtime.DataRoot, profile.Relative("rom/" + id + ".bin"));
                    if (!File.Exists(path)) continue;
                    try
                    {
                        var objects = RoomDecoder.Decode(id, File.ReadAllBytes(path), profile).Objects;
                        var menu = objects.FirstOrDefault(o => o.Type == 1 && ScriptValue.Str(o.Graphic) == "OMS_menu");
                        if (menu == null) continue;
                        Vector2 center = new Vector2(menu.X, menu.Y) - menuAnchor + new Vector2(w / 2, h / 2);
                        var symbols = objects.FirstOrDefault(o => o.Type == 1 && ScriptValue.Str(o.Graphic) == "OMS_symbols");
                        if (symbols != null)
                        {
                            Vector2 pos = new Vector2(symbols.X, symbols.Y) - symbolAnchor - center;
                            sequelSymbolsRelative = new Rect(pos.x, pos.y,
                                sequelSelectorSymbols.width, sequelSelectorSymbols.height);
                        }
                        var selected = objects.Where(o => o.Type == 1 && ScriptValue.Str(o.Graphic) == "OMS_selected").ToArray();
                        if (selected.Length == 3 || selected.Length == 4)
                        {
                            var top = selected.OrderBy(o => o.Y).First();
                            // In the four-position tutorial, the bottom slot is
                            // not an SH3 action. Use the left and right extremes.
                            var sides = selected.Where(o => o != top).OrderBy(o => o.X).ToArray();
                            var candidate = new[] { top, sides[0], sides[sides.Length - 1] }.Select(o =>
                            {
                                Vector2 pos = new Vector2(o.X, o.Y) - selectedAnchor - center;
                                return new Rect(pos.x, pos.y, bw, bh);
                            }).ToArray();
                            bool valid = candidate.All(r => sequelMenuRelative.Contains(r.center));
                            for (int i = 0; i < candidate.Length; i++)
                                for (int j = 0; j < i; j++)
                                    valid &= !candidate[i].Overlaps(candidate[j]);
                            if (valid) sequelHitsRelative = candidate;
                        }
                        break;
                    }
                    catch (Exception ex)
                    {
                        Debug.LogWarning("SH3 optional OMS layout: " + ex.Message);
                    }
                }
            }
            catch (Exception ex)
            {
                DisposeSequelSelector();
                Debug.LogWarning("SH3 optional Orphan 2 selector unavailable: " + ex.Message);
            }
        }

        private Texture2D LoadSequelSelectorTexture(Orphan2GameRuntime profile, string name, out Vector2 anchor)
        {
            anchor = Vector2.zero;
            string path = ResourceResolver.Resolve(runtime.DataRoot, profile.Relative("gfx/transform0/" + name + ".png"));
            if (!File.Exists(path))
                path = ResourceResolver.Resolve(runtime.DataRoot, "sh2/gfx/transform0/" + name + ".png");
            if (!File.Exists(path)) return null;
            byte[] bytes = File.ReadAllBytes(path);
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(bytes, false)) throw new InvalidDataException("PNG decode failed: " + name);
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                anchor = new Vector2(texture.width / 2f, texture.height / 2f);
                // Original PNG anchors; replacement images without oFFs use their center.
                for (int p = 8; p <= bytes.Length - 12;)
                {
                    int count = ReadSelectorInt(bytes, p);
                    if (count < 0 || count > bytes.Length - p - 12) break;
                    if (count == 9 && bytes[p + 4] == 111 && bytes[p + 5] == 70 &&
                        bytes[p + 6] == 70 && bytes[p + 7] == 115 && bytes[p + 16] == 0)
                    {
                        anchor = new Vector2(ReadSelectorInt(bytes, p + 8), ReadSelectorInt(bytes, p + 12));
                        break;
                    }
                    p += count + 12;
                }
                return texture;
            }
            catch
            {
                Destroy(texture);
                throw;
            }
        }

        private static int ReadSelectorInt(byte[] data, int p)
        {
            return unchecked((int)(((uint)data[p] << 24) | ((uint)data[p + 1] << 16) |
                ((uint)data[p + 2] << 8) | data[p + 3]));
        }

        private void DisposeSequelSelector()
        {
            if (sequelSelectorMenu != null) Destroy(sequelSelectorMenu);
            if (sequelSelectorSymbols != null) Destroy(sequelSelectorSymbols);
            if (sequelSelectorSelected != null) Destroy(sequelSelectorSelected);
            sequelSelectorMenu = sequelSelectorSymbols = sequelSelectorSelected = null;
            sequelHitsRelative = null;
        }

        private void LayoutSequelSelector(float w, float h, out Rect art, out Rect eye, out Rect item, out Rect hand)
        {
            // Preserve the same size cap and native menu proportions as SH2.
            float scale = Mathf.Min(1f, 92f / Mathf.Max(sequelMenuRelative.width, sequelMenuRelative.height),
                (w - 8) / sequelMenuRelative.width, (h - 68) / sequelMenuRelative.height);
            float aw = sequelMenuRelative.width * scale;
            float ah = sequelMenuRelative.height * scale;
            Vector2 c = new Vector2(Mathf.Clamp(selectorOrigin.x, 4 + aw / 2, w - 4 - aw / 2),
                Mathf.Clamp(selectorOrigin.y, 34 + ah / 2, h - 30 - ah / 2));
            art = CenteredRect(c, aw, ah);
            eye = PlaceSequelRect(sequelHitsRelative[0], c, scale);
            item = PlaceSequelRect(sequelHitsRelative[1], c, scale);
            hand = PlaceSequelRect(sequelHitsRelative[2], c, scale);
        }

        private static Rect PlaceSequelRect(Rect relative, Vector2 center, float scale)
        {
            return new Rect(center.x + relative.x * scale, center.y + relative.y * scale,
                relative.width * scale, relative.height * scale);
        }

        private void DrawSequelSelector(Rect art, Rect eye, Rect item, Rect hand, Vector2 mouse)
        {
            GUI.DrawTexture(art, InterfacePalette.TextureFor(sequelSelectorMenu));
            Rect highlight = eye.Contains(mouse) ? eye : item.Contains(mouse) ? item : hand.Contains(mouse) ? hand : new Rect();
            if (highlight.width > 0) GUI.DrawTexture(highlight, sequelSelectorSelected);
            float scale = art.width / sequelMenuRelative.width;
            GUI.DrawTexture(PlaceSequelRect(sequelSymbolsRelative, art.center, scale), InterfacePalette.TextureFor(sequelSelectorSymbols));
        }

        private int optionsPage;
        private readonly AdvancedAudioMenu advancedAudio = new AdvancedAudioMenu();
        private string optionsFontInput, optionsFontMessage;
        private bool selectorClearFocus;
        private void SetOptionsPage(int page)
        {
            optionsPage = page;
            selectorClearFocus = true;
        }
        private void BackSelectorOptions()
        {
            if (optionsPage == 4) { if (advancedAudio.Back()) SetOptionsPage(2); return; }
            if (optionsPage == 5) { SetOptionsPage(2); return; }
            if (optionsPage == 6) { SetOptionsPage(3); return; }
            if (optionsPage == 7) { SetOptionsPage(1); return; }
            if (optionsPage == 8) { SetOptionsPage(2); return; }
            if (optionsPage == 9) { SetOptionsPage(3); return; }
            if (optionsPage != 0) { SetOptionsPage(0); return; }
            selectorOptionsOpen = false;
        }
        private void ApplyLocalPreset(bool enhanced)
        {
            TrilogyPreferences.ApplyPreset(2,enhanced);
            AtmosphereOptions.ApplyPreset(2, enhanced);
            if (sessionAudio != null)
            {
                sessionAudio.Stop();
                sessionAudio.Replacements = TrilogyPreferences.AudioPreference(2);
                ResetAudioObservation();
            }
            AudioUi(enhanced ? "ui.preset.enhanced" : "ui.preset.classic");
        }
        private void DrawSelectorOptions(float width, float height)
        {
            if (selectorClearFocus) { GUI.FocusControl(""); GUIUtility.keyboardControl=0; selectorClearFocus=false; }
            Fill(new Rect(0, 0, width, height), Color.black);
            DrawTiledPanel(new Rect(8, 8, width - 16, height - 16));
            int page = optionsPage;
            string[] headings = { "Options", "Display Options", "Audio Options", "Gameplay Options", "Advanced Audio Options", "Shared SoundFont", "Critical Timing Visuals", "Post-Processing", "Combat Radio", "Controller Settings" };
            GUI.Label(new Rect(30,18,width-60,24),headings[page],PanelText(15,TextAnchor.MiddleCenter));
            Rect Row(int y) => new Rect(30,y,width-60,30);
            var label = PanelText(12);
            if (page == 0)
            {
                if (FlatButton(Row(70),"Display Options")) SetOptionsPage(1);
                if (FlatButton(Row(115),"Audio Options")) SetOptionsPage(2);
                if (FlatButton(Row(160),"Gameplay Options")) SetOptionsPage(3);
            }
            else if (page == 1)
            {
                if (FlatButton(Row(55),"Fullscreen: "+OptionsWidgets.OnOff(Screen.fullScreen)))
                { Screen.fullScreen=!Screen.fullScreen; PlayerPrefs.SetInt(AudioPrefix+"Fullscreen",Screen.fullScreen?1:0); PlayerPrefs.Save(); }
                OptionsWidgets.Resolution(Row(95),FlatButton);
                if (FlatButton(Row(135), "Enhanced Graphics: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedGraphics(2)))) TrilogyPreferences.ToggleGraphicsMaster(2);
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && TrilogyPreferences.EnhancedGraphics(2);
                if (FlatButton(Row(175), "Replacement Graphics: " + OptionsWidgets.OnOff(TrilogyPreferences.GraphicsPreference(2)) + " (restart)")) TrilogyPreferences.ToggleGraphicsReplacement(2);
                if (FlatButton(Row(215), "Post-Processing Settings")) SetOptionsPage(7);
                GUI.enabled = enabled;
                if (FlatButton(Row(255), (UseSequelSelector ? "" : "[Selected] ") + "Original Interaction Interface")) SetSelectorPreference(false);
                GUI.enabled = enabled && SequelSelectorAvailable;
                if (FlatButton(Row(295), (UseSequelSelector ? "[Selected] " : "") + "Orphan 2 Style")) SetSelectorPreference(true);
                GUI.enabled = enabled;
                if (FlatButton(Row(335), "Interface Palette: " + InterfacePalette.Name)) InterfacePalette.Cycle();
            }
            else if (page == 2 && sessionAudio != null)
            {
                AudioSlider(width,48,"Master Volume","Volume",masterAudioVolume,v=>{masterAudioVolume=v;AudioListener.volume=v;});
                AudioSlider(width,88,"Music Volume","Music",sessionAudio.MusicVolume,v=>sessionAudio.MusicVolume=v);
                AudioSlider(width,128,"Sound Effects","Effects",sessionAudio.EffectsVolume,v=>sessionAudio.EffectsVolume=v);
                AudioSlider(width,168,"Ambience Volume","Ambience",sessionAudio.AmbienceVolume,v=>sessionAudio.AmbienceVolume=v);
                AudioSlider(width,208,"Voice Volume","Voice",sessionAudio.VoiceVolume,v=>sessionAudio.VoiceVolume=v);
                if (FlatButton(Row(248), "Enhanced Audio: " + OptionsWidgets.OnOff(TrilogyPreferences.EnhancedAudio(2))))
                { TrilogyPreferences.ToggleAudioMaster(2); sessionAudio.Stop(); ResetAudioObservation(); }
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && TrilogyPreferences.EnhancedAudio(2);
                if (FlatButton(Row(281), "Replacement Audio: " + OptionsWidgets.OnOff(sessionAudio.ReplacementPreference)))
                { TrilogyPreferences.SetAudioReplacement(2, !sessionAudio.ReplacementPreference); sessionAudio.Stop(); sessionAudio.Replacements = TrilogyPreferences.AudioPreference(2); ResetAudioObservation(); }
                if (FlatButton(new Rect(30, 314, (width - 66) / 2, 30), "Radio Static")) SetOptionsPage(8);
                GUI.enabled = enabled && sessionAudio.Replacements;
                if (FlatButton(new Rect(width / 2 + 3, 314, (width - 66) / 2, 30), "Advanced")) { advancedAudio.Begin(runtime.DataRoot, 2, sessionAudio); SetOptionsPage(4); }
                GUI.enabled = enabled;
                if (FlatButton(Row(347), "Voice Playback: " + OptionsWidgets.OnOff(sessionAudio.VoiceEnabled)))
                { sessionAudio.VoiceEnabled = !sessionAudio.VoiceEnabled; if (!sessionAudio.VoiceEnabled) sessionAudio.StopVoice(); PlayerPrefs.SetInt(AudioPrefix + "VoiceEnabled", sessionAudio.VoiceEnabled ? 1 : 0); PlayerPrefs.Save(); }
                GUI.enabled = enabled;
                if (FlatButton(Row(380), "Shared SoundFont")) { optionsFontInput = TrilogySoundFont.CustomPath; SetOptionsPage(5); }
            }
            else if (page == 3)
            {
                bool enabled=GUI.enabled; GUI.enabled=enabled&&!Combat.Active;
                if (FlatButton(Row(55),"Enhanced Combat: "+OptionsWidgets.OnOff(TrilogyPreferences.Combat(2)))) TrilogyPreferences.Toggle(TrilogyPreferences.CombatKey(2),0);
                GUI.enabled=enabled;
                if (FlatButton(Row(95),"Critical Timing Style: "+CriticalTimingVisual.Name)) CriticalTimingVisual.Cycle();
                if (FlatButton(Row(135),"Timing Visual Settings")) SetOptionsPage(6);
                GUI.enabled=enabled&&!Combat.Active;
                if (FlatButton(new Rect(30,218,(width-66)/2,30),"Classic Preset")) ApplyLocalPreset(false);
                if (FlatButton(new Rect(width/2+3,218,(width-66)/2,30),"Enhanced Preset")) ApplyLocalPreset(true);
                GUI.enabled=enabled;

                if (FlatButton(Row(258),"Controller Settings")) SetOptionsPage(9);
                string[] languages={"en","de","es","fr","it","pt"};
                string language=PlayerPrefs.GetString(AudioPrefix+"Language",runtime.Localization.Language);
                if (FlatButton(Row(175),"Language: "+language+" (next launch)"))
                { PlayerPrefs.SetString(AudioPrefix+"Language",languages[(System.Array.IndexOf(languages,language)+1)%languages.Length]);PlayerPrefs.Save(); }
            }
            else if (page == 9) ControllerOptions.Draw(new Rect(30,55,width-60,225),FlatButton,label);
            else if (page == 4)
            {
                advancedAudio.Draw(new Rect(22,45,width-44,height-67),FlatButton,label);
                if (!advancedAudio.Open) SetOptionsPage(2);
                return;
            }
            else if (page == 5) OptionsWidgets.SoundFont(new Rect(30,55,width-60,170),FlatButton,label,ref optionsFontInput,ref optionsFontMessage,key=>AudioUi(key));
            else if (page == 6) OptionsWidgets.Timing(new Rect(30,48,width-60,320),FlatButton,label);
            else if (page == 7 && TrilogyPreferences.EnhancedGraphics(2))
                AtmosphereOptions.Display(new Rect(30,48,width-60,320), runtime.DataRoot, 2, FlatButton, label);
            else if (page == 8 && TrilogyPreferences.EnhancedAudio(2))
                AtmosphereOptions.Radio(new Rect(30,48,width-60,320), 2, FlatButton, label);
            if (FlatButton(new Rect(20,height-38,width-40,28),"Back")) BackSelectorOptions();
        }

        private void SetSelectorPreference(bool sequel)
        {
            preferSequelSelector = sequel && SequelSelectorAvailable;
            PlayerPrefs.SetInt(SequelSelectorPreference, preferSequelSelector ? 1 : 0);
            PlayerPrefs.Save();
            ClearSelection();
        }
    }
}
