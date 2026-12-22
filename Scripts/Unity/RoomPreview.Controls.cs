using System;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class RoomPreview
    {
        private bool controlsOpen;
        private int controlsPage;
        private PCAction? captureAction;
        private int captureSlot, captureFrame;
        private int captureConsumedFrame = -1;
        private string bindingMessage;
        private const int BindingsPerPage = 6;
        private int ControlsPages => (PCKeyBindings.Actions.Length + BindingsPerPage - 1) / BindingsPerPage;
        private static readonly string[] BindingNames =
        {
            "Inventory", "Equip / use item", "Reload handgun", "First aid kit", "Map",
            "Up / forward", "Right / turn right", "Down / back", "Left / turn left",
            "Continue", "Confirm / examine", "Back / skip / pause", "Eye", "Hand", "Mouth (Orphan 1)",
            "Item interaction", "Previous page", "Next page", "Beginning", "End", "Fullscreen", "Cycle world preset"
        };

        private void OpenControls()
        {
            controlsOpen = true;
            audioPlayer?.UIHook("ui.controls.open");
            controlsPage = 0;
            captureAction = null;
            bindingMessage = null;
        }

        private void CloseControls()
        {
            if (controlsOpen) audioPlayer?.UIHook("ui.controls.close");
            controlsOpen = false;
            captureAction = null;
            bindingMessage = null;
        }

        private void BeginCapture(PCAction action, int slot)
        {
            captureAction = action;
            audioPlayer?.UIHook("ui.keybind.start");
            captureSlot = slot;
            captureFrame = Time.frameCount;
            bindingMessage = null;
        }

        // Capture runs before global shortcuts. The captured key never reaches
        // navigation, confirmation, debug, fullscreen or gameplay in this frame.
        private bool HandleBindingCapture()
        {
            if (!controlsOpen || !captureAction.HasValue) return false;
            if (Time.frameCount <= captureFrame) return true;
            captureConsumedFrame = Time.frameCount;
            var action = captureAction.Value;
            if (PCGamepadInput.BackPressed) { captureAction = null; audioPlayer?.UIHook("ui.back", "ui.select"); return true; }
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                if (action == PCAction.Back && PCKeyBindings.Get(action, 1 - captureSlot) != KeyCode.Escape)
                {
                    ApplyBinding(action, KeyCode.Escape);
                    return true;
                }
                captureAction = null;
                audioPlayer?.UIHook("ui.back", "ui.select");
                return true;
            }
            if (captureSlot == 1 && Input.GetKeyDown(KeyCode.Delete))
            {
                ApplyBinding(action, KeyCode.None);
                return true;
            }
            if (!Input.anyKeyDown) return true;
            foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
            {
                if (key == KeyCode.None || (int)key > 296 || !Input.GetKeyDown(key)) continue;
                ApplyBinding(action, key);
                break;
            }
            return true;
        }

        private void ApplyBinding(PCAction action, KeyCode key)
        {
            if (!PCKeyBindings.TrySet(action, captureSlot, key, out bindingMessage))
            {
                audioPlayer?.UIHook("ui.keybind.reject");
                return;
            }
            captureAction = null;
            runtime.Scheduler.Host.RefreshLanguage();
            audioPlayer?.UIHook("ui.keybind.accept", "ui.select");
        }

        private void DrawControls()
        {
            bool menuEnabled = GUI.enabled;
            if (captureConsumedFrame == Time.frameCount && !captureAction.HasValue) GUI.enabled = false;
            MenuPanel(T("Controls"));
            var style = dialogueSkin.Text(runtime.State);
            style.fontSize = 9;
            GUI.Label(new Rect(20, 43, 110, 13), T("Action"), style);
            GUI.Label(new Rect(132, 43, 54, 13), T("Primary"), style);
            GUI.Label(new Rect(190, 43, 50, 13), T("Alternate"), style);
            for (int row = 0; row < BindingsPerPage; row++)
            {
                int index = controlsPage * BindingsPerPage + row;
                if (index >= PCKeyBindings.Actions.Length) break;
                var action = PCKeyBindings.Actions[index];
                float y = 57 + row * 22;
                GUI.Label(new Rect(20, y, 110, 21), T(BindingNames[index]), style);
                for (int slot = 0; slot < 2; slot++)
                {
                    var rect = new Rect(130 + slot * 54, y, 52, 20);
                    bool old = GUI.enabled;
                    GUI.enabled = old && !captureAction.HasValue;
                    if (ActionButton(rect, PCKeyBindings.Label(PCKeyBindings.Get(action, slot)))) BeginCapture(action, slot);
                    GUI.enabled = old;
                }
            }
            bool enabled = GUI.enabled;
            GUI.enabled = enabled && !captureAction.HasValue && controlsPage > 0;
            if (ActionButton(new Rect(20, 191, 36, 19), "<")) controlsPage--;
            GUI.enabled = enabled && !captureAction.HasValue && controlsPage + 1 < ControlsPages;
            if (ActionButton(new Rect(200, 191, 36, 19), ">")) controlsPage++;
            GUI.enabled = enabled;
            GUI.Label(new Rect(100, 192, 70, 15), (controlsPage + 1) + " / " + ControlsPages, style);
            if (captureAction.HasValue)
            {
                dialogueSkin.SymmetricFrame(new Rect(16, 66, 224, 118), runtime.State);
                string prompt = T(captureAction.Value == PCAction.Back ? "Press a key for Back. Cancel closes capture. Delete clears an alternate." : "Press a new key. Escape cancels. Delete clears an alternate.");
                GUI.Label(new Rect(25, 74, 206, 76), prompt + "\n" + (bindingMessage == null ? "" : T(bindingMessage)), style);
                if (ActionButton(new Rect(74, 153, 108, 22), T("Cancel"))) captureAction = null;
            }
            else
            {
                if (ActionButton(new Rect(20, 215, 106, 22), T("Reset bindings")))
                {
                    PCKeyBindings.Reset();
                    audioPlayer?.UIHook("ui.keybind.reset");
                    bindingMessage = null;
                    runtime.Scheduler.Host.RefreshLanguage();
                }
                if (ActionButton(new Rect(130, 215, 106, 22), T("Back"))) CloseControls();
            }
            GUI.enabled = menuEnabled;
        }

        private string BindingHint(string label, PCAction action) => T(label) + " (" + (PCGamepadInput.Active ? PCGamepadInput.Describe(action) ?? PCKeyBindings.Describe(action) : PCKeyBindings.Describe(action)) + ")";
    }
}
