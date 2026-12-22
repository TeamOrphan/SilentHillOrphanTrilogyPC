using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    internal sealed class AdvancedAudioMenu
    {
        private sealed class MapChoice
        {
            public string Name, Path;
        }
        private readonly List<MapChoice> choices = new List<MapChoice>();
        private readonly Dictionary<AudioMapEntry, float> edited = new Dictionary<AudioMapEntry, float>();
        private AudioMapFile document;
        private List<AudioMapEntry> filtered = new List<AudioMapEntry>();
        private string search = "", message = "", category = "All";
        private bool assignedOnly = true;
        private int choice, page, game;
        private GameAudio audio;
        private string root;
        private AudioMapEntry previewEntry;
        public bool Open { get; private set; }

        public void Begin(string root, int game, GameAudio audio)
        {
            this.root = root; this.game = game; this.audio = audio;
            Open = true; search = ""; category = "All"; assignedOnly = true;
            choices.Clear(); edited.Clear(); choice = page = 0; message = "";
            string title = AudioHookRegistry.Folder(root, game);
            void Add(string name, string directory) => choices.Add(new MapChoice { Name = name, Path = Path.Combine(directory, "audio_map.ini") });
            string overrides = OverrideConfigurationInitializer.OverrideRoot(root);
            Add("Overrides: " + title, Path.Combine(overrides, title, "audio"));
            Add("Overrides: shared", Path.Combine(overrides, "shared", "audio"));
            if (File.Exists(AudioHookRegistry.LegacyMapPath(root, game)))
                Add("Game Data (Legacy): " + title, Path.Combine(root, title, "audio"));
            string midiFolder = game == 2 ? "volumes/01" : "sfx/mid";
            string native = Path.Combine(root, title, midiFolder);
            if (File.Exists(Path.Combine(native, "audio_map.ini"))) Add("Game Data: Native MIDI Folder", native);
            foreach (string package in ResourceResolver.OverrideRoots(root))
            {
                string name = Path.GetFileName(package);
                if (!string.Equals(Path.GetFullPath(package), Path.GetFullPath(overrides), StringComparison.OrdinalIgnoreCase))
                {
                    Add(name + ": " + title, Path.Combine(package, title, "audio"));
                    Add(name + ": shared", Path.Combine(package, "shared", "audio"));
                }
                foreach (string legacy in new[] { Path.Combine(package, title, midiFolder), Path.Combine(package, "shared") })
                    if (File.Exists(Path.Combine(legacy, "audio_map.ini"))) Add(name + ": " + Path.GetRelativePath(package, legacy), legacy);
            }
            Load();
        }

        private void Load()
        {
            edited.Clear(); page = 0;
            try
            {
                document = AudioMapFile.Load(choices[choice].Path);
                var known = AudioHookRegistry.KnownHooks(root, game);
                document.IncludeDirectSamples(choices[choice].Path,known);
            }
            catch (Exception ex) { document = AudioMapFile.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".ini")); message = ex.Message; }
            Filter();
        }

        private void Filter()
        {
            filtered = document.Entries.GroupBy(e => e.Hook, StringComparer.Ordinal).Select(g => g.Last())
                .Where(e => (!assignedOnly || !string.IsNullOrWhiteSpace(e.Files)) &&
                    (category == "All" || e.Hook.StartsWith(category + ".", StringComparison.Ordinal)) &&
                    (e.Hook.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0 || e.Files.IndexOf(search, StringComparison.OrdinalIgnoreCase) >= 0))
                .OrderBy(e => e.Hook, StringComparer.Ordinal).ToList();
            page = 0;
        }

        private void Save()
        {
            try
            {
                document.SaveVolumes(choices[choice].Path, edited.Keys);
                Load(); audio?.ReloadMappings(); message = "Saved. New playbacks use the updated gain.";
            }
            catch (Exception ex) { message = "Save failed: " + ex.Message; }
        }

        public bool Back()
        {
            if (edited.Count > 0) { message = "Save or discard edits before leaving."; return false; }
            audio?.StopPreview(); previewEntry = null; Open = false; return true;
        }

        private void Change(AudioMapEntry entry, float value)
        {
            value = Mathf.Round(Mathf.Clamp01(value) * 100) / 100f;
            if (Mathf.Approximately(entry.Volume, value)) return;
            if (!edited.ContainsKey(entry)) edited[entry] = entry.Volume;
            entry.Volume = value;
            if (Mathf.Approximately(edited[entry], value)) edited.Remove(entry);
            if (previewEntry == entry) audio?.SetPreviewVolume(value);
        }

        public void Draw(Rect bounds, Func<Rect,string,bool> button, GUIStyle label)
        {
            if (!Open) return;
            float w = bounds.width, h = bounds.height;
            PCGamepadInput.BeginGroup(bounds);
            try
            {
                float small = Mathf.Max(16, h / 17f);
                float font = label.fontSize > 0 ? label.fontSize : 12;
                var tiny = new GUIStyle(label) { fontSize = Mathf.Max(8, Mathf.RoundToInt(font * .82f)), clipping = TextClipping.Clip };
                GUI.Label(new Rect(0,0,w-2,small), choices[choice].Name, label);
                bool previous = button(new Rect(0,small,w*.49f,small), "Previous Map");
                bool nextMap = button(new Rect(w*.51f,small,w*.49f,small), "Next Map");
                if (previous || nextMap)
                {
                    // IMGUI buttons are drawn independently; direction comes from the clicked half.
                    if (edited.Count > 0) message = "Save or discard edits first.";
                    else { audio?.StopPreview(); previewEntry = null; choice = (choice + (previous ? -1 : 1) + choices.Count) % choices.Count; Load(); }
                }
                GUI.Label(new Rect(0,small*2,w*.22f,small), "Search", tiny);
                string nextSearch = GUI.TextField(new Rect(w*.22f,small*2,w*.78f,small), search);
                if (nextSearch != search) { search = nextSearch; Filter(); }
                if (button(new Rect(0,small*3,w*.49f,small), assignedOnly ? "Assigned Only" : "All Hooks")) { assignedOnly = !assignedOnly; Filter(); }
                if (button(new Rect(w*.51f,small*3,w*.49f,small), "Filter: " + char.ToUpperInvariant(category[0]) + category.Substring(1)))
                {
                    string[] cats = { "All", "music", "ambience", "combat", "monster", "ui", "voice", "sound", "doc", "item", "interaction", "nav", "puzzle", "door", "cutscene" };
                    category = cats[(Array.IndexOf(cats,category)+1)%cats.Length]; Filter();
                }
                int perPage = Mathf.Max(1, Mathf.FloorToInt((h-small*8)/(small*2.45f)));
                int pages = Mathf.Max(1, (filtered.Count+perPage-1)/perPage);
                page = Mathf.Clamp(page,0,pages-1);
                for (int i = 0; i < perPage && page*perPage+i < filtered.Count; i++)
                {
                    var entry = filtered[page*perPage+i];
                    float y = small*(4+i*2.45f);
                    GUI.Label(new Rect(0,y,w*.80f,small), entry.Hook, tiny);
                    GUI.Label(new Rect(w*.81f,y,w*.19f,small), Mathf.RoundToInt(entry.Volume*100)+"%", tiny);
                    bool old = GUI.enabled; GUI.enabled = old && !string.IsNullOrWhiteSpace(entry.Files);
                    float next = PCGamepadInput.Slider(new Rect(0,y+small,w*.62f,small),entry.Volume,0,1);
                    if (!Mathf.Approximately(entry.Volume,next)) Change(entry,next);
                    if (button(new Rect(w*.64f,y+small,w*.17f,small), "Play")) { previewEntry = entry; audio?.PreviewReplacement(Path.GetDirectoryName(choices[choice].Path),entry,entry.Volume); }
                    if (button(new Rect(w*.83f,y+small,w*.17f,small), "100%")) Change(entry,1);
                    GUI.enabled = old;
                    // Show the filename below the slider.
                    GUI.Label(new Rect(0,y+small*1.65f,w,small*.7f), new GUIContent(entry.Files,entry.Files),tiny);
                }
                float bottom = h-small*4;
                if (button(new Rect(0,bottom,w*.23f,small),"<")) page = Mathf.Max(0,page-1);
                GUI.Label(new Rect(w*.25f,bottom,w*.50f,small), (page+1)+" / "+pages+" ("+filtered.Count+")", tiny);
                if (button(new Rect(w*.77f,bottom,w*.23f,small),">")) page = Mathf.Min(pages-1,page+1);
                if (button(new Rect(0,bottom+small,w*.24f,small),"Save")) Save();
                if (button(new Rect(w*.25f,bottom+small,w*.24f,small),"Discard")) { audio?.StopPreview(); previewEntry = null; Load(); }
                if (button(new Rect(w*.50f,bottom+small,w*.24f,small),"Reset All")) foreach (var e in document.Entries.GroupBy(e=>e.Hook).Select(g=>g.Last()).Where(e=>!string.IsNullOrWhiteSpace(e.Files))) Change(e,1);
                if (button(new Rect(w*.75f,bottom+small,w*.25f,small),"Stop")) { audio?.StopPreview(); previewEntry = null; }
                GUI.Label(new Rect(0,bottom+small*2,w,small), message, tiny);
                if (button(new Rect(0,bottom+small*3,w,small),"Back")) Back();
            }
            finally { PCGamepadInput.EndGroup(); }
        }
    }
}
