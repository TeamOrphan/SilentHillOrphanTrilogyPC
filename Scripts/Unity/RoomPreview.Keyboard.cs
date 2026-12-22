using System;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private string keyboardMenu;
        private int keyboardMenuIndex, keyboardMenuCount, keyboardMenuDrawIndex;
        private int keyboardConfirmFrame = -1;
        private bool keyboardMenuVisible;
        private string drawingKeyboardMenu;

        // Menu buttons keep their existing mouse callbacks; the keyboard
        // selects the same enabled buttons, without synthesizing mouse clicks.
        private string KeyboardMenuContext()
        {
            if (runtime == null) return null;
            if (languageOpen) return "language:" + firstLanguage;
            if (optionsOpen) return controlsOpen ? "controls:" + controlsPage : "options:" + optionPage;
            if (pauseOpen) return confirmTitle ? "confirm-title" : "pause";
            if (debugMenu) return "debug:" + gameRuntime.IsSequel;
            if (startMenu) return continueConfirmation ? "continue-confirmation" : "title";
            if (preparingRoom || dissolveRemaining > 0 || runtime.Error != null) return null;
            var request = runtime.Scheduler.Host.PendingUI;
            if (request != null && request.Opcode == 25)
                return "choice:" + runtime.RoomId + ":" + request.Id;
            if (request == null && runtime.Combat.PlayerDead && !runtime.ForegroundBusy)
                return "game-over";
            return null;
        }

        private void SyncKeyboardMenu(string context)
        {
            if (context == keyboardMenu) return;
            keyboardMenu = context;
            keyboardMenuIndex = keyboardMenuCount = 0;
            keyboardConfirmFrame = -1;
            keyboardMenuVisible = false;
        }

        private void BeginKeyboardMenuDraw()
        {
            drawingKeyboardMenu = KeyboardMenuContext();
            SyncKeyboardMenu(drawingKeyboardMenu);
            keyboardMenuDrawIndex = 0;
        }

        private void EndKeyboardMenuDraw()
        {
            if (drawingKeyboardMenu != null && drawingKeyboardMenu == KeyboardMenuContext())
            {
                keyboardMenuCount = keyboardMenuDrawIndex;
                keyboardMenuIndex = Mathf.Clamp(keyboardMenuIndex, 0, Mathf.Max(0, keyboardMenuCount - 1));
            }
            drawingKeyboardMenu = null;
        }

        private bool KeyboardMenuButton(out bool focused)
        {
            focused = false;
            if (Event.current.type != EventType.Repaint || !GUI.enabled ||
                drawingKeyboardMenu == null || drawingKeyboardMenu != KeyboardMenuContext()) return false;
            int index = keyboardMenuDrawIndex++;
            focused = !PCGamepadInput.Active && keyboardMenuVisible && index == keyboardMenuIndex;
            if (!focused || keyboardConfirmFrame != Time.frameCount) return false;
            keyboardConfirmFrame = -1;
            return true;
        }

        private bool HandleMenuKeys(PCKeyboardInput keys)
        {
            string context = KeyboardMenuContext();
            SyncKeyboardMenu(context);
            if (context == null) return false;
            if (keys.Direction >= 0)
            {
                int delta = keys.Direction == 0 || keys.Direction == 3 ? -1 : 1;
                keyboardMenuIndex = Mathf.Clamp(keyboardMenuIndex + delta, 0,
                    Mathf.Max(0, keyboardMenuCount - 1));
                keyboardMenuVisible = true;
            }
            else if (keys.Home || keys.End)
            {
                keyboardMenuIndex = keys.Home ? 0 : Mathf.Max(0, keyboardMenuCount - 1);
                keyboardMenuVisible = true;
            }
            else if (keys.Confirm || keys.Continue)
            {
                keyboardMenuVisible = true;
                keyboardConfirmFrame = Time.frameCount;
            }
            return true;
        }

        // True means a global menu owns this frame's keyboard input. Script
        // choices are handled here too, but the room scheduler still ticks.
        private bool HandleGlobalKeyboard(PCKeyboardInput keys)
        {
            if (runtime == null) return true;
            if (HandleBindingCapture()) return true;
            if (keys.Fullscreen)
            {
                fullscreen = !fullscreen;
                Screen.fullScreen = fullscreen;
                SavePreferences();
                return true;
            }
            if (keys.Debug && !languageOpen && !startMenu && !optionsOpen && !pauseOpen)
            {
                debugMenu = !debugMenu;
                return true;
            }
            if(startMenu && continueConfirmation)
            {
                if(keys.Escape){continueConfirmation=false;PCGamepadInput.ConsumePointer();}
                else if(keys.Confirm||keys.Continue)ConfirmContinue();
                return true;
            }
            if (keys.Escape)
            {
                if (languageOpen)
                {
                    if (!firstLanguage) { languageOpen = false; audioPlayer?.UIHook("ui.back"); }
                    return true;
                }
                if (debugMenu) { debugMenu = false; return true; }
                if (controlsOpen) CloseControls();
                else if (optionsOpen) BackOptions();
                else if (confirmTitle) confirmTitle = false;
                else if (pauseOpen) pauseOpen = false;
                else if (startMenu) return true;
                else return false; // gameplay Escape has its own context priority
                audioPlayer?.UIHook("ui.back");
                return true;
            }
            if (optionsOpen && (optionPage == 4 || optionPage == 5) && GUIUtility.keyboardControl != 0) return true;
            return HandleMenuKeys(keys) || languageOpen || startMenu || debugMenu || optionsOpen || pauseOpen;
        }

        private bool KeyboardHudAvailable => !IsMapView &&
            (gameRuntime.IsSequel ? !FullSequelScene && !IsSequelPuzzle :
                runtime.RoomId != "2e" && PuzzleExitScript() == null &&
                ScriptValue.Int(runtime.State.Get("m9")) == 0);

        private bool HandleGameplayKeyboard(PCKeyboardInput keys)
        {
            if (runtime.Error != null) return false;
            var request = runtime.Scheduler.Host.PendingUI;
            if (request != null)
            {
                // Script menu buttons are owned by the global menu router.
                if (request.Opcode == 25) return true;
                if (preparingRoom && request.Opcode != 55) return true;
                if (dialogueId != request.Id)
                {
                    dialogueId = request.Id;
                    dialogueScroll = Vector2.zero;
                }
                if (keys.Escape)
                {
                    // The original scheduler checks whether this sequence is skippable.
                    bool accepted = runtime.Scheduler.SkipSequence(request.Id);
                    if (!accepted && (IsDocumentPage(request) || examineReturnRoom != null))
                        accepted = runtime.Scheduler.CompleteUI(request.Id);
                    if (accepted) audioPlayer?.UIHook("dialogue.skip", "ui.select");
                }
                else if (keys.Continue || keys.Confirm)
                {
                    if (runtime.Scheduler.CompleteUI(request.Id)) audioPlayer?.UIHook("dialogue.advance", "ui.select");
                }
                else if (keys.Home) dialogueScroll.y = 0;
                else if (keys.End) dialogueScroll.y = float.MaxValue;
                else if (keys.PageDelta != 0) dialogueScroll.y += keys.PageDelta * 100;
                else if (keys.Direction == 0) dialogueScroll.y -= 24;
                else if (keys.Direction == 2) dialogueScroll.y += 24;
                return true;
            }
            if (preparingRoom || runtime.Combat.PlayerDead) return false;

            if (keys.Escape)
            {
                // A timed enemy attack need not prevent pausing; never close
                // a scripted puzzle/map or activate a room object while busy.
                if (runtime.Busy)
                {
                    if (!inventoryOpen && !IsMapView && target == null &&
                        !IsSequelPuzzle && PuzzleExitScript() == null)
                    {
                        pauseOpen = true;
                        audioPlayer?.UIHook("ui.back");
                    }
                    return true;
                }
                if (inventoryOpen) CloseInventoryKeyboard();
                else if (IsMapView) CloseMapKeyboard();
                else if (target != null) target = null;
                else if (IsSequelPuzzle || PuzzleExitScript() != null)
                {
                    var exit = FindPuzzleExitObject();
                    if (exit != null && exit.Active && exit.Eligible || gameRuntime.IsSequel && runtime.RoomId == "lightWaitingRoomDrawing" && runtime.History.Count > 0)
                    {
                        audioPlayer?.UIHook("ui.back");
                        ActivatePuzzleExit(exit);
                    }
                }
                else { pauseOpen = true; audioPlayer?.UIHook("ui.back"); }
                return true;
            }
            if (IsMapView)
            {
                if (!runtime.Busy)
                {
                    if (keys.Map) CloseMapKeyboard();
                    else if (keys.PageDelta != 0 || keys.Direction >= 0)
                    {
                        int delta = keys.PageDelta != 0 ? -keys.PageDelta :
                            keys.Direction == 0 || keys.Direction == 1 ? 1 : -1;
                        ChangeMapFloorKeyboard(delta);
                    }
                }
                return true;
            }
            if (inventoryOpen)
            {
                if (!runtime.Busy)
                {
                    if (keys.Inventory) CloseInventoryKeyboard();
                    else if (keys.EquipOrUse) UseSelectedInventoryItem(true);
                    else if (keys.Confirm || keys.Continue) ExamineSelectedInventoryItem(true);
                    else if (keys.Direction >= 0 || keys.PageDelta != 0)
                    {
                        MoveInventorySelection(keys.Direction, keys.PageDelta);
                    }
                }
                return true;
            }

            // SH2 permits reload requests during an attack wait, but never
            // when the UI has a pending dialog or a puzzle owns the input.
            if (keys.Reload)
            {
                if (KeyboardHudAvailable && target == null && (gameRuntime.IsSequel || !runtime.Busy))
                {
                    if (runtime.Combat.CanReload) audioPlayer?.UIHook("ui.select");
                    runtime.Combat.RequestReload();
                }
                return true;
            }
            if (runtime.Busy) return false;
            if (keys.Bypass && gameRuntime.IsSequel)
            {
                runtime.RequestWeaponTargetBypass();
                return true;
            }
            if (IsSequelPuzzle || PuzzleExitScript() != null)
            {
                if (scalpelKeyboardControls && gameRuntime.IsSequel && keys.Direction >= 0 &&
                    Orphan2PuzzleControls.TryCut(runtime, keys.Direction)) focus = null;
                return keys.Direction >= 0;
            }
            if (keys.Inventory)
            {
                if (KeyboardHudAvailable) OpenInventory();
                return true;
            }
            if (keys.Map)
            {
                if (KeyboardHudAvailable && target == null && !runtime.Combat.Active &&
                    runtime.State.Quantity("invMap") > 0)
                {
                    audioPlayer?.UIHook("ui.map", "ui.select");
                    if (gameRuntime.IsSequel) OpenSequelMap();
                    else { runtime.OpenCurrentMap(); preparingRoom = IsMapView; }
                }
                return true;
            }
            if (keys.EquipOrUse || keys.WeaponTrigger)
            {
                if (KeyboardHudAvailable && target == null)
                {
                    if (runtime.Combat.CanEquip) { audioPlayer?.UIHook("ui.select"); runtime.Combat.ToggleWeapon(); }
                    else if (!gameRuntime.IsSequel && !runtime.Combat.Active)
                        runtime.ActionKey("actionkey_num1");
                }
                return true;
            }
            if (keys.FirstAid)
            {
                if (KeyboardHudAvailable && target == null && runtime.FirstAidCount() > 0)
                {
                    if (gameRuntime.IsSequel) audioPlayer?.UIHook("ui.select");
                    runtime.UseFirstAid();
                }
                return true;
            }
            if (runtime.Combat.Active) return false;
            if (keys.Interaction != 0)
            {
                KeyboardInteraction(keys.Interaction);
                return true;
            }
            if (keys.Direction >= 0)
            {
                if (target == null) NavigateKeyboard(keys.Direction);
                return true;
            }
            return false;
        }

        private void NavigateKeyboard(int direction)
        {
            bool corridor = gameRuntime.IsSequel && (runtime.RoomId == "3" || runtime.RoomId == "9");
            var action = PCKeyboardRules.ChooseNavigation(runtime.Objects.Where(o => o.Active && o.Eligible &&
                    o.Definition.Script != null && (!gameRuntime.IsSequel || o.Definition.Type != 4)),
                NavigationCursor, direction, corridor);
            if (action == null || runtime.Busy) return;
            trace?.WriteLine("PC NAV " + runtime.RoomId + " " + direction + " " + action.Definition.Script);
            target = focus = null;
            ActivateDirectObject(action);
        }

        private void KeyboardInteraction(int number)
        {
            var action = target;
            if (action == null)
            {
                float scale = DisplayScale;
                Vector3 mouse = PCGamepadInput.MousePosition;
                var pos = new Vector2((mouse.x - (Screen.width - 256 * scale) / 2) / scale,
                    (Screen.height - mouse.y - (Screen.height - 256 * scale) / 2) / scale);
                if (!InsideRoom(pos)) return;
                action = runtime.Objects.AsEnumerable().Reverse().FirstOrDefault(o => Hit(o, ToRoom(pos)));
            }
            if (action == null || !action.Active || !action.Eligible || runtime.HasSlot(action, 32)) return;
            if (number == 4)
            {
                if (runtime.State.Inventory.Count == 0) return;
                target = action;
                OpenInventory();
                return;
            }
            int slot = number == 1 ? 9 : number == 3 && !gameRuntime.IsSequel ? 17 : 0;
            if (number == 2)
            {
                int[] hands = { 15, 10, 13, 11, 12 };
                slot = gameRuntime.IsSequel ? hands.FirstOrDefault(x => runtime.HasSlot(action, x)) :
                    hands.LastOrDefault(x => runtime.HasSlot(action, x));
            }
            if (slot != 0 && runtime.HasSlot(action, slot))
            {
                target = null;
                audioPlayer?.UIHook("ui.interaction.select." + (slot == 9 ? "E" : slot == 17 ? "M" : "H"), "ui.select");
                runtime.Activate(action, slot);
            }
        }

        private void MoveInventorySelection(int direction, int pageDelta)
        {
            int next = PCKeyboardRules.InventoryIndex(selectedItem, items.Count, direction, pageDelta);
            if (next != selectedItem) audioPlayer?.UIHook("ui.select");
            selectedItem = next;
            inventoryPage = selectedItem / 12;
        }

        private void CloseInventoryKeyboard()
        {
            inventoryOpen = false;
            // Clear the contextual selector on keyboard close; the next room
            // click can select a fresh item target.
            target = null;
            audioPlayer?.UIHook("ui.inventory.close", "ui.back");
        }

        private RoomRuntime examineReturnRuntime;
        private RoomObjectState examineReturnTarget;
        private string examineReturnItemId;

        private void ClearInventoryExamineReturn()
        {
            examineReturnRoom = null;
            examineReturnRuntime = null;
            examineReturnTarget = null;
            examineReturnItemId = null;
        }

        private void RestoreInventoryAfterExamine()
        {
            if (examineReturnRoom == null) return;
            if (!ReferenceEquals(runtime, examineReturnRuntime) || runtime.RoomId != examineReturnRoom ||
                runtime.Error != null || IsMapView || runtime.Combat.PlayerDead || runtime.DeathInProgress ||
                (gameRuntime.IsSequel && runtime.Combat.Active))
            {
                ClearInventoryExamineReturn();
                return;
            }
            if (runtime.Busy || runtime.Scheduler.Host.PendingUI != null) return;

            // The original room object instance must still be present, active
            // and eligible. Never retarget a similarly named/reloaded object.
            var owner = examineReturnTarget;
            bool targetValid = owner == null || runtime.Objects.Contains(owner) && owner.Active && owner.Eligible;
            if (!targetValid)
            {
                target = null;
                inventoryOpen = false;
                ClearInventoryExamineReturn();
                return;
            }
            target = owner;
            string preferredItem = examineReturnItemId;
            ClearInventoryExamineReturn();
            RefreshInventoryItems(preferredItem);
            inventoryOpen = true;
            menuRoom = runtime.RoomId;
            audioPlayer?.UIHook("ui.inventory.return");
        }

        private void ExamineSelectedInventoryItem(bool keyboard = false)
        {
            if (items.Count == 0 || runtime.Busy || runtime.Error != null) return;
            var item = items[Mathf.Clamp(selectedItem, 0, items.Count - 1)];
            if (runtime.State.Quantity(item.Id) <= 0) return;
            audioPlayer?.UIHook("ui.inventory.examine");
            examineReturnRoom = runtime.RoomId;
            examineReturnRuntime = runtime;
            examineReturnTarget = target;
            examineReturnItemId = item.Id;
            inventoryOpen = false;
            target = null;
            runtime.ItemAction(item.Id, 9);
        }

        private void UseSelectedInventoryItem(bool keyboard = false)
        {
            if (items.Count == 0) return;
            var item = items[Mathf.Clamp(selectedItem, 0, items.Count - 1)];
            if (target == null && !item.Special) return;
            if (target != null && (!runtime.Objects.Contains(target) || !target.Active || !target.Eligible)) return;
            if (keyboard) audioPlayer?.UIHook("ui.select");
            var owner = target;
            target = null;
            inventoryOpen = false;
            if (owner != null) runtime.ItemAction(item.Id, 16, owner);
            else runtime.ItemAction(item.Id, 45);
        }

        private void CloseMapKeyboard()
        {
            audioPlayer?.UIHook("ui.back");
            if (gameRuntime.IsSequel) CloseSequelMap();
            else
            {
                runtime.CloseMap();
                focus = target = null;
                entryVisuals = null;
                preparingRoom = true;
                dissolveRemaining = 0;
            }
        }

        private void ChangeMapFloorKeyboard(int delta)
        {
            string[] ids = gameRuntime.IsSequel ? SequelMapFloors.Select(f => sequelMapPrefix + f).ToArray() :
                new[] { "floor_base", "floor1", "floor2" };
            int index = Array.IndexOf(ids, runtime.RoomId);
            int next = index + delta;
            if (index < 0 || next < 0 || next >= ids.Length) return;
            audioPlayer?.UIHook("ui.map", "ui.select");
            if (gameRuntime.IsSequel) { runtime.Load(ids[next]); ResetMapPresentation(); }
            else
            {
                runtime.SwitchMapFloor(ids[next]);
                focus = target = null;
                entryVisuals = null;
                preparingRoom = true;
                dissolveRemaining = 0;
            }
        }
    }
}
