using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using SilentHillPort.Core;

namespace SilentHillPort.Orphan3
{
    public sealed class Orphan3AssetCatalog
    {
        public sealed class Entry
        {
            public int Descriptor, Png, FrameCount, Width, Height;
            public string Evidence;
        }
        public const int PhonePng = 0x02000056;
        public const int MapIconPng = 0x02000174;
        public const int MapTilePng = 0x020000a8;
        private readonly Orphan3GameRuntime game;
        private readonly string bindingsPath;
        private readonly Dictionary<string, int[]> bindings = new Dictionary<string, int[]>();
        public List<Entry> Entries { get; } = new List<Entry>();
        public string Error { get; private set; } = "";

        public Orphan3AssetCatalog(Orphan3GameRuntime runtime)
        {
            game = runtime;
            bindingsPath = Path.Combine(game.LogDirectory, "asset_bindings.txt");
            var phone = SafeReferences(game.Tables.PhoneResourceCandidates);
            var picture = SafeReferences(game.Tables.PictureResourceCandidates);
            var map = SafeReferences(game.Tables.MapResourceCandidates);
            var sizes = new Dictionary<int, int[]>();
            foreach (int id in game.Resources.Ids("png"))
            {
                try { sizes[id] = Orphan3Compositor.PngSize(game.Resources.Read(id, "png")); }
                catch (Exception) { }
            }
            foreach (int id in game.Resources.Ids("bin"))
            {
                try
                {
                    var sprite = Orphan3Sprite.Decode(game.Resources.Read(id, "bin", ResourceResolver.GraphicsOverridesEnabled));
                    if (sprite.Frames.Length == 0 || !sizes.TryGetValue(sprite.PngId, out var size)) continue;
                    if (sprite.Rectangles.Any(r => r[2] <= 0 || r[3] <= 0 || r[0]+r[2] > size[0] || r[1]+r[3] > size[1])) continue;
                    string evidence = sprite.PngId == PhonePng ? "Phone (user identified)" : sprite.PngId == MapTilePng ? "Map tiles (user identified)" : sprite.PngId == MapIconPng ? "Map icon (user identified)" : phone.Contains(id) ? "Phone initializer" : picture.Contains(id) ? "Picture initializer" : map.Contains(id) ? "HUD/map candidate" : id == 0x010001af ? "Inventory (verified)" : "Unclassified";
                    Entries.Add(new Entry { Descriptor=id, Png=sprite.PngId, FrameCount=sprite.Frames.Length, Width=size[0], Height=size[1], Evidence=evidence });
                }
                catch (Exception) { /* Non-descriptor binary slot. */ }
            }
            try
            {
                var report = new StringBuilder("descriptor,png,frames,width,height,evidence\n");
                foreach (var e in Entries) report.AppendLine($"{e.Descriptor:x8},{e.Png:x8},{e.FrameCount},{e.Width},{e.Height},{e.Evidence}");
                File.WriteAllText(Path.Combine(game.LogDirectory, "asset_catalog.csv"), report.ToString());
                var frames = new StringBuilder("descriptor,png,frame,x,y,width,height,transform\n");
                foreach (var entry in Entries.Where(e => e.Png == PhonePng || e.Png == MapTilePng || e.Evidence == "Picture initializer"))
                {
                    var sprite = game.Visuals.Sprite(entry.Descriptor);
                    for (int i = 0; i < sprite.Frames.Length; i++)
                    {
                        int[] logical = sprite.Frames[i];
                        int[] crop = sprite.Rectangles[logical[0]];
                        frames.AppendLine($"{entry.Descriptor:x8},{entry.Png:x8},{i},{string.Join(",",crop)},{logical[1]}");
                    }
                }
                File.WriteAllText(Path.Combine(game.LogDirectory, "asset_frames.csv"), frames.ToString());
                var grids = new StringBuilder();
                for (int floor = 1; floor <= 3; floor++)
                {
                    string key = floor == 1 ? "b" : floor == 2 ? "c" : "d";
                    grids.AppendLine("Floor " + floor + " native map:");
                    foreach (var row in game.Tables.Matrix("GameMidlet." + key + ".[[B")) grids.AppendLine(string.Join(",", row));
                    grids.AppendLine("Navigation:");
                    foreach (var row in game.Tables.Matrix("k." + key + ".[[B")) grids.AppendLine(string.Join(",", row));
                }
                File.WriteAllText(Path.Combine(game.LogDirectory, "map_grid_audit.txt"), grids.ToString());
                File.WriteAllText(Path.Combine(game.LogDirectory, "map_method_audit.txt"), game.Tables.MapMethodAudit());
                File.WriteAllText(Path.Combine(game.LogDirectory, "asset_references.txt"),
                    "Phone k.i(I)V mode 1: " + string.Join(",",phone.Select(x=>x.ToString("x8"))) + "\nPicture mode 2: " + string.Join(",",picture.Select(x=>x.ToString("x8"))) + "\nHUD/map method candidates: " + string.Join(",",map.Select(x=>x.ToString("x8"))));
                if (File.Exists(bindingsPath))
                    foreach (string line in File.ReadAllLines(bindingsPath))
                    {
                        string[] p = line.Split(' ');
                        if (p.Length == 3 && int.TryParse(p[1], NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int id) && int.TryParse(p[2], out int frame) && Valid(id,frame)) bindings[p[0]] = new[] {id,frame};
                    }
            }
            catch (Exception ex) { Error = ex.Message; }
        }

        private int[] SafeReferences(Func<int[]> read)
        {
            try { return read(); }
            catch (Exception ex) { Error = ex.Message; return Array.Empty<int>(); }
        }
        private bool Valid(int descriptor,int frame) => Entries.Any(e=>e.Descriptor==descriptor && frame>=0 && frame<e.FrameCount);
        public int[] Binding(string key) => bindings.TryGetValue(key,out var pair) ? pair : null;
        public void Bind(string key,int descriptor,int frame)
        {
            if (!Valid(descriptor,frame)) return;
            bindings[key]=new[] {descriptor,frame};
            Save();
        }
        public void Unbind(string key) { bindings.Remove(key); Save(); }
        private void Save()
        {
            try { File.WriteAllLines(bindingsPath,bindings.OrderBy(p=>p.Key).Select(p=>$"{p.Key} {p.Value[0]:x8} {p.Value[1]}")); }
            catch (Exception ex) { Error=ex.Message; }
        }
        public Entry MapDescriptor => Entries.Where(e => e.Png == MapTilePng).OrderByDescending(e => e.FrameCount).FirstOrDefault();
        public int[] MapFrame(int value)
        {
            var selected = Binding("map." + value);
            if (selected != null && Entries.Any(e => e.Descriptor == selected[0] && e.Png == MapTilePng)) return selected;
            // A map value selects an animation, not an atlas frame. Only an
            // explicit inspector binding may be returned as a single frame.
            return null;
        }
        public int[] PhonePreview()
        {
            var selected = Binding("phone");
            if (selected != null && Entries.Any(e => e.Descriptor == selected[0] && e.Png == PhonePng)) return selected;
            selected = null;
            // Show the largest validated frame using the identified phone PNG
            // as a labeled candidate; never infer native button geometry from it.
            int bestArea = 0;
            foreach (var e in Entries.Where(e=>e.Png==PhonePng))
            {
                var sprite = game.Visuals.Sprite(e.Descriptor);
                for (int i=0;i<sprite.Frames.Length;i++)
                {
                    var r=sprite.Rectangles[sprite.Frames[i][0]];
                    if (r[2]*r[3] > bestArea) { bestArea=r[2]*r[3]; selected=new[] {e.Descriptor,i}; }
                }
            }
            return selected;
        }
    }
}
