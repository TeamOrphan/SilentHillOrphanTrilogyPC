using System;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    public sealed partial class ScriptBootstrap
    {
        private bool modManagerOpen;
        private ModCatalog modCatalog;
        private int modIndex;
        private Vector2 modListScroll;
        private Vector2 modDescriptionScroll;
        private string modMessage;
        private bool modDirty;
        private const float ModRowHeight = 37f;
        private const float ModListHeight = 266f;

        private string GameDataRoot => Path.GetFullPath(Path.Combine(Application.dataPath, "..", gameDataFolder));

        private ModCatalog CreateModCatalog()
        {
            return new ModCatalog(GameDataRoot, json => JsonUtility.FromJson<ModManifest>(json),
                manifest => JsonUtility.ToJson(manifest, true),
                message => Debug.Log(message));
        }

        private void OpenModManager()
        {
            modManagerOpen = true;
            LauncherHook("ui.mod.open");
            selectionIndex = ModsSelectionIndex;
            modDirty = false;
            modIndex = 0;
            modListScroll = modDescriptionScroll = Vector2.zero;
            ReloadModManager();
        }

        private void ReloadModManager()
        {
            try
            {
                modCatalog = CreateModCatalog();
                modIndex = Mathf.Clamp(modIndex, 0, Math.Max(0, modCatalog.Entries.Count - 1));
                modMessage = null;
                modDirty = false;
                modDescriptionScroll = Vector2.zero;
                RevealModSelection();
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                modCatalog = null;
                modMessage = "Unable to read Mods: " + ex.Message;
            }
        }

        private void CloseModManager()
        {
            modManagerOpen = false;
            LauncherHook("ui.mod.close");
            modCatalog = null;
            modDirty = false;
            modMessage = null;
        }

        private void ApplyModManager()
        {
            if (modCatalog == null) return;
            try
            {
                modCatalog.Save();
                modCatalog.Apply();
                AtmosphereOptions.Reload();
                InitializeLauncherAudio();
                LauncherHook("ui.mod.apply");
                CloseModManager();
                error = null;
            }
            catch (Exception ex)
            {
                Debug.LogException(ex, this);
                modMessage = "Unable to save load order: " + ex.Message;
            }
        }

        private void RevealModSelection()
        {
            if (modCatalog == null) return;
            float top = modIndex * ModRowHeight;
            if (top < modListScroll.y) modListScroll.y = top;
            if (top + ModRowHeight > modListScroll.y + ModListHeight)
                modListScroll.y = top + ModRowHeight - ModListHeight;
            modListScroll.y = Mathf.Clamp(modListScroll.y, 0,
                Mathf.Max(0, modCatalog.Entries.Count * ModRowHeight - ModListHeight));
        }

        private void SelectMod(int index)
        {
            if (modCatalog == null || modCatalog.Entries.Count == 0) return;
            int next = Mathf.Clamp(index, 0, modCatalog.Entries.Count - 1);
            if (next != modIndex) modDescriptionScroll = Vector2.zero;
            modIndex = next;
            RevealModSelection();
        }

        private void ToggleMod(int index)
        {
            if (modCatalog != null && modCatalog.Toggle(index))
            {
                modDirty = true;
                LauncherHook(modCatalog.Entries[index].Enabled ? "ui.mod.enable" : "ui.mod.disable", "ui.mod.toggle");
            }
        }

        private void MoveMod(int delta)
        {
            if (modCatalog == null || !modCatalog.Move(modIndex, delta)) return;
            LauncherHook("ui.mod.reorder");
            modIndex += delta;
            modDirty = true;
            RevealModSelection();
        }

        private void HandleModManagerInput(PCKeyboardInput keys)
        {
            if (keys.Escape) { CloseModManager(); return; }
            if (keys.Continue) { ApplyModManager(); return; }
            if (modCatalog == null) return;
            if (keys.Direction == 0) SelectMod(modIndex - 1);
            else if (keys.Direction == 2) SelectMod(modIndex + 1);
            else if (keys.Direction == 3) MoveMod(-1);
            else if (keys.Direction == 1) MoveMod(1);
            else if (keys.Home) SelectMod(0);
            else if (keys.End) SelectMod(modCatalog.Entries.Count - 1);
            else if (keys.PageDelta != 0) SelectMod(modIndex + keys.PageDelta * 7);
            else if (keys.Confirm) ToggleMod(modIndex);
        }

        private void DrawModManager()
        {
            const float width = 720f, height = 480f;
            float scale = Mathf.Min(1.5f, Mathf.Min(Screen.width / width, Screen.height / height));
            Matrix4x4 previousMatrix = GUI.matrix;
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - width * scale) / 2f,
                (Screen.height - height * scale) / 2f, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                LauncherPanel(new Rect(0, 0, width, height), "Mod Manager");
                LauncherLabel(new Rect(18, 30, 684, 24), "Highest priority at the top. Enabled mods apply to the next game launch.");
                var label = new GUIStyle(GUI.skin.label) { wordWrap = true, richText = false };
                var rowStyle = new GUIStyle(GUI.skin.button) { alignment = TextAnchor.MiddleLeft, clipping = TextClipping.Clip, richText = false };
                bool hasSelection = modCatalog != null && modCatalog.Entries.Count > 0;
                ModEntry selected = hasSelection ? modCatalog.Entries[modIndex] : null;
                if (modCatalog != null)
                {
                    LauncherLabel(new Rect(18, 57, 370, 22), "Installed Packages (" + modCatalog.Entries.Count + ")");
                    modListScroll = PCGamepadInput.BeginScrollView(new Rect(18, 80, 366, ModListHeight), modListScroll,
                        new Rect(0, 0, 344, Mathf.Max(ModListHeight, modCatalog.Entries.Count * ModRowHeight)));
                    for (int i = 0; i < modCatalog.Entries.Count; i++)
                    {
                        ModEntry entry = modCatalog.Entries[i];
                        float y = i * ModRowHeight;
                        Color previous = GUI.color;
                        if (i == modIndex) GUI.color = new Color(1f, 0.76f, 0.42f);
                        if (LauncherButton(new Rect(0, y, 265, 33), (i + 1) + ". " + entry.Title, rowStyle))
                            SelectMod(i);
                        GUI.color = previous;
                        bool oldEnabled = GUI.enabled;
                        GUI.enabled = oldEnabled && entry.Valid;
                        if (LauncherButton(new Rect(270, y, 70, 33), !entry.Valid ? "Invalid" : entry.Enabled ? "On" : "Off"))
                        {
                            SelectMod(i);
                            ToggleMod(i);
                        }
                        GUI.enabled = oldEnabled;
                    }
                    PCGamepadInput.EndScrollView();
                    if (!hasSelection)
                        LauncherLabel(new Rect(22, 90, 344, 90), "No mods installed. Create a folder under Mods and select Rescan. A missing manifest is generated automatically.", label);
                }
                LauncherPanel(new Rect(396, 80, 306, ModListHeight), "Package Details");
                if (selected != null)
                {
                    string details = selected.Title + "\nFolder: " + selected.Id + "\n" +
                        (!selected.Valid ? "Invalid manifest: " + selected.Error : (selected.Enabled ? "Enabled" : "Disabled") + (selected.Legacy ? " (auto-generated metadata)" : "")) +
                        "\n\n" + selected.Description;
                    float textHeight = Mathf.Max(208, label.CalcHeight(new GUIContent(details), 260));
                    modDescriptionScroll = PCGamepadInput.BeginScrollView(new Rect(404, 105, 290, 230), modDescriptionScroll,
                        new Rect(0, 0, 264, textHeight));
                    LauncherLabel(new Rect(0, 0, 260, textHeight), details, label);
                    PCGamepadInput.EndScrollView();
                }
                bool enabled = GUI.enabled;
                GUI.enabled = enabled && hasSelection && modIndex > 0;
                if (LauncherButton(new Rect(18, 352, 112, 30), "Move Up")) MoveMod(-1);
                GUI.enabled = enabled && hasSelection && modIndex + 1 < modCatalog.Entries.Count;
                if (LauncherButton(new Rect(138, 352, 112, 30), "Move Down")) MoveMod(1);
                // Rescan cannot discard unsaved user edits. Apply or cancel first.
                GUI.enabled = enabled && !modDirty;
                if (LauncherButton(new Rect(258, 352, 126, 30), "Rescan")) ReloadModManager();
                GUI.enabled = enabled;
                LauncherLabel(new Rect(18, 389, 684, 40), modMessage ?? (modDirty ? "Unsaved changes. Apply to save, Cancel to discard." :
                    "Up/Down: select | Left/Right: priority | " + PCKeyBindings.Describe(PCAction.Confirm) + ": toggle | " +
                    PCKeyBindings.Describe(PCAction.Continue) + ": apply | " + PCKeyBindings.Describe(PCAction.Back) + ": cancel"), label);
                GUI.enabled = enabled && modCatalog != null;
                if (LauncherButton(new Rect(396, 435, 146, 32), "Apply & Back")) ApplyModManager();
                GUI.enabled = enabled;
                if (LauncherButton(new Rect(550, 435, 152, 32), "Cancel")) CloseModManager();
            }
            finally { GUI.matrix = previousMatrix; }
        }
    }
}
