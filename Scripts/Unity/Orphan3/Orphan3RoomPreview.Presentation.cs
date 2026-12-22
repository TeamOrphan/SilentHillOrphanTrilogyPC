using System;
using System.Linq;
using UnityEngine;
using SilentHillPort.Orphan3;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        // Shared with CombatMouse: changing presentation must not move hit tests.
        private const float PlayRoomX = 72f;
        private const float PlayRoomY = 0f;
        private const float PlayPanelWidth = 400f;
        private const float PlayPanelHeight = 256f;
        private bool pauseOpen, showLiveDiagnostics;
        private Vector2 messageScroll;
        private float messageScrollMax;
        private string lastMessageText;

        private void DrawMessageText(Rect bounds, string text)
        {
            if (lastMessageText != text)
            {
                lastMessageText = text;
                messageScroll = Vector2.zero;
            }
            var style = PanelText(12);
            style.padding = new RectOffset(0, 0, 0, 0);
            float contentWidth = bounds.width;
            float textHeight = ControllerPromptText.Height(text,contentWidth,style);
            bool scroll = textHeight > bounds.height;
            if (scroll)
            {
                contentWidth = Mathf.Max(1, bounds.width - 18);
                textHeight = ControllerPromptText.Height(text,contentWidth,style);
            }
            messageScrollMax = Mathf.Max(0, textHeight - bounds.height);
            var ev = Event.current;
            if (scroll && PCGamepadInput.Type(ev) == EventType.ScrollWheel && bounds.Contains(PCGamepadInput.Position))
            {
                messageScroll.y += ev.delta.y * 12;
                PCGamepadInput.Use(ev);
            }
            if (scroll)
            {
                float x = bounds.xMax - 16;
                if (PanelButton(new Rect(x, bounds.y, 16, 16), "▲")) messageScroll.y -= 24;
                if (PanelButton(new Rect(x, bounds.yMax - 16, 16, 16), "▼")) messageScroll.y += 24;
                var track = new Rect(x, bounds.y + 17, 16, Mathf.Max(1, bounds.height - 34));
                Notebook.Draw(track, true);
                float thumbHeight = Mathf.Min(track.height, Mathf.Max(8, track.height * bounds.height / textHeight));
                float travel = track.height - thumbHeight;
                messageScroll.y = Mathf.Clamp(messageScroll.y, 0, messageScrollMax);
                int id = GUIUtility.GetControlID(48130, FocusType.Passive, track);
                if ((PCGamepadInput.Type(ev) == EventType.MouseDown && PCGamepadInput.ButtonIndex(ev) == 0 && track.Contains(PCGamepadInput.Position)) ||
                    (PCGamepadInput.Type(ev) == EventType.MouseDrag && GUIUtility.hotControl == id))
                {
                    GUIUtility.hotControl = id;
                    messageScroll.y = travel > 0 ? messageScrollMax * Mathf.Clamp01((PCGamepadInput.Position.y - track.y - thumbHeight / 2) / travel) : 0;
                    PCGamepadInput.Use(ev);
                }
                else if (PCGamepadInput.Type(ev) == EventType.MouseUp && GUIUtility.hotControl == id)
                {
                    GUIUtility.hotControl = 0;
                    PCGamepadInput.Use(ev);
                }
                var thumb = new Rect(x, track.y + (messageScrollMax > 0 ? travel * messageScroll.y / messageScrollMax : 0), 16, thumbHeight);
                Notebook.Draw(thumb, true, thumb.Contains(PCGamepadInput.Position) || GUIUtility.hotControl == id);
            }
            messageScroll.x = 0;
            messageScroll.y = Mathf.Clamp(messageScroll.y, 0, messageScrollMax);
            PCGamepadInput.BeginGroup(new Rect(bounds.x, bounds.y, contentWidth, bounds.height));
            try { ControllerPromptText.Draw(new Rect(0, -messageScroll.y, contentWidth, Mathf.Max(textHeight, bounds.height)), text, style); }
            finally { PCGamepadInput.EndGroup(); }
        }

        private bool DrawMenuArt(Rect bounds)
        {
            const int descriptor = 0x01000222, animation = 0x01000091;
            if (Event.current.type != EventType.Repaint) return true;
            try
            {
                var sprite = runtime.Visuals.Sprite(descriptor);
                var clip = runtime.Visuals.Animation(animation);
                int group = Orphan3CombatGraphics.GroupAt(clip, Time.unscaledTime * 1000f, true);
                var parts = Orphan3Compositor.Compose(new Orphan3SceneLayer { Descriptor = descriptor, Animation = animation }, sprite, clip, group, true);
                if (parts.Count == 0) return false;
                int left = parts.Min(part => part.X), top = parts.Min(part => part.Y);
                int w = parts.Max(part => part.X + part.Width) - left;
                int h = parts.Max(part => part.Y + part.Height) - top;
                if (w <= 0 || h <= 0) return false;
                float scale = Mathf.Min(bounds.width / w, bounds.height / h);
                Vector2 origin = bounds.center - new Vector2(w * scale / 2, h * scale / 2);
                foreach (var part in parts)
                {
                    var texture = Frame(descriptor, sprite, part);
                    if (texture != null) GUI.DrawTexture(new Rect(origin.x + (part.X - left) * scale,
                        origin.y + (part.Y - top) * scale, part.Width * scale, part.Height * scale), texture);
                }
                return true;
            }
            catch (Exception ex)
            {
                if (errors.Add("Title menu art: " + ex.Message)) Debug.LogWarning("SH3 title menu art: " + ex.Message);
                return false;
            }
        }

        private void DrawPolishedTitle(float w, float h)
        {
            Fill(new Rect(0, 0, w, h), Color.black);
            if(continueConfirmation)
            {
                float pw=Mathf.Min(240,w-8);
                var panel=new Rect((w-pw)/2,(h-136)/2,pw,136);
                DrawTiledPanel(panel);
                string Local(string key)=>PCInterfaceLocalization.Resolve(runtime.Localization.Language,key);
                var style=PanelText(11,TextAnchor.MiddleCenter);
                GUI.Label(new Rect(panel.x+12,panel.y+8,pw-24,24),Local("Continue checkpoint?"),PanelText(14,TextAnchor.MiddleCenter));
                GUI.Label(new Rect(panel.x+12,panel.y+37,pw-24,25),Local("Character: ")+(continueCharacter??Local("Unknown")),style);
                GUI.Label(new Rect(panel.x+12,panel.y+63,pw-24,24),Local("Area: ")+continueRoom,style);
                var cancel=new Rect(panel.x+12,panel.y+99,(pw-26)/2,26);
                var proceed=new Rect(cancel.xMax+2,cancel.y,cancel.width,cancel.height);
                if(PCGamepadInput.Active)
                {
                    PCGamepadInput.Prompt(cancel,PadGlyph.East,Local("Cancel"),style);
                    PCGamepadInput.Prompt(proceed,PadGlyph.South,Local("Continue"),style);
                }
                else if(PanelButton(cancel,Local("Cancel")))continueConfirmation=false;
                else if(PanelButton(proceed,Local("Continue")))ContinueGame();
                return;
            }
            float artWidth = 0;
            if (TryAtlas(0x02000184, out var splash))
            {
                artWidth = Mathf.Min(w * .56f, h * splash.width / splash.height);
                DrawFittedTexture(splash, new Rect(w - artWidth, 0, artWidth, h));
            }
            float available = Mathf.Max(1, w - artWidth);
            float menuWidth = Mathf.Min(210, available - 16);
            menuWidth = Mathf.Max(1, menuWidth);
            float x = (available - menuWidth) / 2;
            if (!DrawMenuArt(new Rect(8, 16, Mathf.Max(1, available - 16), 88)))
                GUI.Label(new Rect(0, 36, available, 50), "Silent Hill: Orphan 3", FixedInk(new GUIStyle(GUI.skin.label)
                { fontSize = 24, alignment = TextAnchor.MiddleCenter }, Color.white));
            if (FlatButton(new Rect(x, 116, menuWidth, 32), (runtime.Localization.Language == "en" && !runtime.Localization.TryOverride(465, out _) ? "New Game" : runtime.Localization.Resolve(465)))) NewGame();
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && runtime.Checkpoints.Exists;
            if (FlatButton(new Rect(x, 153, menuWidth, 32), (runtime.Localization.Language == "en" && !runtime.Localization.TryOverride(466, out _) ? "Continue Game" : runtime.Localization.Resolve(466)))) { OpenContinueConfirmation(); return; }
            GUI.enabled = enabled;
            if (FlatButton(new Rect(x, 190, menuWidth, 32), "Options")) selectorOptionsOpen = true;
            if (FlatButton(new Rect(x, 227, menuWidth, 32), "Return to Game Selection")) returnToSelection?.Invoke();
            if (status.StartsWith("CONTINUE ERROR", StringComparison.Ordinal))
                GUI.Label(new Rect(8, 270, Mathf.Max(1, available - 16), 42), status, FixedInk(new GUIStyle(GUI.skin.label) { wordWrap = true }, Color.white));
            if (showLiveDiagnostics) GUI.Label(new Rect(8, h - 20, w - 16, 20), $"{runtime.Resources.Count} slots / {runtime.Tables.Count} tables / {runtime.Rules.OperationCount} operations");
        }

        private void DrawPausePanel()
        {
            Fill(new Rect(0, 0, PlayPanelWidth, PlayPanelHeight), new Color(0, 0, 0, .85f));
            const float x = 104, w = 192;
            DrawTiledPanel(new Rect(x - 8, 22, w + 16, 212));
            GUI.Label(new Rect(x + 12, 30, w - 24, 23), "Paused", PanelText(14, TextAnchor.MiddleCenter));
            if (FlatButton(new Rect(x + 8, 58, w - 16, 32), "Resume")) pauseOpen = false;
            if (FlatButton(new Rect(x + 8, 96, w - 16, 32), "Save Game (F5)"))
            {
                pauseOpen = false;
                Play.SaveCheckpoint();
            }
            if (FlatButton(new Rect(x + 8, 134, w - 16, 32), "Options")) selectorOptionsOpen = true;
            if (FlatButton(new Rect(x + 8, 172, w - 16, 32), "Return to Title")) LeaveCombatToTitle();
        }

        private void DrawLiveDiagnostics(float x, float y, float w)
        {
            var state = runtime.State;
            Fill(new Rect(x, y, w, 40), new Color(0, 0, 0, .85f));
            GUI.Label(new Rect(x + 3, y + 1, w - 6, 15), $"Area {state.Area} / Face {state.Facing} / Event {state.Event} / HP {state.Health}", NoHoverText(new GUIStyle(GUI.skin.label) { fontSize = 9 }));
            GUI.Label(new Rect(x + 3, y + 15, w - 6, 24), Play.Status, NoHoverText(new GUIStyle(GUI.skin.label) { fontSize = 9, wordWrap = true }));
        }

        private void HudPanel(Rect bounds)
        {
            // PC adaptation, not an assumed original SH3 HUD border atlas.
            Notebook.Draw(bounds, true);
        }

        private bool HudButton(Rect bounds, string text, Texture2D icon, string tooltip, bool circle = false)
        {
            bool clicked = FlatButton(bounds, icon != null ? new GUIContent("", tooltip) : new GUIContent(text, tooltip));
            if (icon != null && Event.current.type == EventType.Repaint)
            {
                if (circle)
                {
                    DrawHudIconBacking(bounds.center);
                    DrawFittedTexture(icon, CenteredRect(bounds.center, 24, 24));
                }
                else DrawFittedTexture(text == "Inventory" ? InterfacePalette.TextureFor(icon) : icon,
                    new Rect(bounds.x + 6, bounds.y + 4, bounds.width - 12, bounds.height - 8));
            }
            return clicked;
        }

        private Texture2D hudIconBacking;

        private void DrawHudIconBacking(Vector2 center)
        {
            if (hudIconBacking == null)
            {
                const int size = 32;
                var pixels = new Color32[size * size];
                for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float distance = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                    if (distance > 15.5f) continue;
                    pixels[y * size + x] = distance > 14.2f ? new Color32(29, 25, 22, 255) :
                        distance > 12.8f ? new Color32(119, 105, 83, 255) : new Color32(57, 49, 39, 255);
                }
                hudIconBacking = new Texture2D(size, size, TextureFormat.RGBA32, false);
                hudIconBacking.SetPixels32(pixels);
                hudIconBacking.Apply();
                hudIconBacking.filterMode = FilterMode.Point;
                hudIconBacking.wrapMode = TextureWrapMode.Clamp;
            }
            GUI.DrawTexture(CenteredRect(center, 32, 32), InterfacePalette.TextureFor(hudIconBacking));
        }

        private bool AidButton(Rect bounds, int count)
        {
            // The inventory descriptor/animation references 020000a4.png.
            // Resolve the kit even when no copies are owned.
            int id = BagIconAvailable(6) ? 6 : 114;
            bool art = BagIconAvailable(id);
            bool clicked = FlatButton(bounds, new GUIContent(art ? "" : "Aid", PCKeyBindings.Format("First aid ({FirstAid})")));
            if (Event.current.type == EventType.Repaint)
            {
                if (art)
                {
                    DrawHudIconBacking(bounds.center);
                    DrawBagIcon(id, CenteredRect(bounds.center, 24, 24));
                }
                var countBounds = new Rect(bounds.xMax - 24, bounds.yMax - 16, 20, 13);
                InteractionNameLabel.Draw(countBounds, count.ToString(), 10, TextAnchor.MiddleRight);
            }
            return clicked;
        }

        private void UseExplorationAid()
        {
            var state = runtime.State;
            if (Modal || pauseOpen || selectorOpen || state.Health >= state.HealthLimit) return;
            int id = state.HasItem(6) ? 6 : state.HasItem(114) ? 114 : -1;
            if (id < 0) return;
            Play.UseStandalone(id);
            PullSequence();
        }

        private void DrawSideControls(float w, float h, float x)
        {
            var state = runtime.State;
            float right = x + w + 8;
            HudPanel(new Rect(0, 0, x, h));
            HudPanel(new Rect(x + w, 0, PlayPanelWidth - x - w, h));
            var label = PanelText(11, TextAnchor.MiddleCenter);
            GUI.Label(new Rect(6, 8, 60, 22), runtime.Localization.Resolve(state.Scenario == 2 ? 486 : 482), label);
            Fill(new Rect(10, 34, 52, 10), new Color(.12f, .12f, .12f));
            Fill(new Rect(11, 35, 50 * Mathf.Clamp01(state.Health / 100f), 8), new Color(.28f, .56f, .27f));
            bool enabled = GUI.enabled;
            bool battle = state.BattlePending >= 0;
            bool allow = battle && !HasMessage && Combat.Active && !Combat.Dead && Combat.CurrentPhase != Orphan3CombatController.Phase.Defeat;
            bool usable = !Modal && !selectorOpen;
            int pool = Orphan3CombatController.WeaponPool(state.EquippedItem);
            if (state.HasItem(state.EquippedItem))
            {
                Rect weapon = new Rect(8, 54, 56, 38);
                GUI.enabled = enabled && allow && !Combat.Aiming;
                bool icon = BagIconAvailable(state.EquippedItem);
                if (FlatButton(weapon, icon ? new GUIContent("", PCKeyBindings.Format(PCGamepadInput.Active ? "Cycle weapon ({EquipWeapon} / {EquipOrUse})" : "Cycle weapon ({EquipWeapon})")) : new GUIContent(Play.Name(state.EquippedItem)))) Combat.CycleWeapon();
                if (icon && Event.current.type == EventType.Repaint) DrawBagIcon(state.EquippedItem, new Rect(12, 57, 48, 32));
                if (pool > 0)
                {
                    GUI.enabled = enabled && (battle ? allow : usable) && Play.CanReloadEquipped;
                    if (FlatButton(new Rect(8, 96, 56, 25), state.Loaded[pool] + "/" + Math.Max(0, state.Counters[pool] - state.Loaded[pool])))
                    {
                        Play.ReloadEquipped();
                    }
                    if (battle && Combat.Reloading || !battle && Play.ExplorationReloading && Play.ExplorationReloadPool == pool)
                    {
                        float progress = battle ? Combat.ReloadProgress : Play.ExplorationReloadProgress;
                        Fill(new Rect(9, 124, 54, 5), Color.black);
                        Fill(new Rect(9, 124, 54 * Mathf.Clamp01(progress), 5), new Color(.7f, .6f, .3f));
                    }
                }
            }
            GUI.enabled = enabled && usable && (state.EventActive || Play.CanForward);
            if (!battle && FlatButton(new Rect(8, 148, 56, 24), state.EventActive ? "Back" : "Forward")) Move(state.EventActive ? 2 : 0);
            GUI.enabled = enabled && usable;
            if (!battle && !state.EventActive)
            {
                if (FlatButton(new Rect(8, 176, 27, 24), "<")) Move(3);
                if (FlatButton(new Rect(37, 176, 27, 24), ">")) Move(1);
                if (FlatButton(new Rect(8, 204, 56, 24), "Turn")) Move(2);
            }
            GUI.enabled = enabled && !battle && (inventoryOpen && !HasMessage || usable);
            if (HudButton(new Rect(right, 12, 56, 40), "Inventory", InventoryButtonIcon(), "Inventory"))
            {
                inventoryOpen = !inventoryOpen;
                inventoryIndex = 0;
                if (!inventoryOpen) ClearSelection();
            }
            if (state.HasItem(121))
            {
                GUI.enabled = enabled && !battle && (mapOpen || usable);
                TryAtlas(Orphan3AssetCatalog.MapIconPng, out var mapTexture);
                if (HudButton(new Rect(right, 60, 56, 40), "Map", mapTexture, "Map", true))
                {
                    if (mapOpen) mapOpen = false; else OpenMap();
                }
            }
            int aid = state.ItemQuantity(6) + state.ItemQuantity(114);
            GUI.enabled = enabled && (battle ? allow && !Combat.Aiming : usable) && aid > 0 && state.Health < state.HealthLimit;
            if (AidButton(new Rect(right, 108, 56, 40), aid))
            {
                if (battle) Combat.Heal(); else UseExplorationAid();
            }
            GUI.enabled = enabled && usable;
            if (FlatButton(new Rect(right, 204, 56, 32), "Menu")) pauseOpen = true;
            GUI.enabled = enabled;
            if (showLiveDiagnostics && battle)
                GUI.Label(new Rect(right, 238, 56, 16), "Enemy " + Combat.EnemyHealth + "%", PanelText(9, TextAnchor.MiddleCenter));
        }
    }
}
