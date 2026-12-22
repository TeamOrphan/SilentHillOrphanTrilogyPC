using System;
using System.Linq;
using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private int examineReturnItem = -1, examineArea, examineFacing, examineEvent, examineWorld, examineLayout;
        private int examineTargetId = -1, examineTargetKind = -1;
        private bool examineEventActive;
        private int mapFloor = 1;
        private bool assetInspector;
        private int assetIndex, assetFrame, assetMapCode;
        private int assetFilter;
        

        private void OpenMap()
        {
            if (!runtime.State.HasItem(121)) return;
            mapFloor = Orphan3MapLayout.PlayerFloor(runtime.Tables, runtime.State);
            mapOpen = true;
            ClearSelection();
        }

        private bool TryAtlas(int id, out Texture2D texture)
        {
            try { texture = Atlas(id); return true; }
            catch (Exception ex)
            {
                texture = null;
                string message = $"Asset {id:x8}: {ex.Message}";
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
                return false;
            }
        }

        private static void DrawFittedTexture(Texture2D texture, Rect bounds)
        {
            if (texture == null) return;
            float scale = Mathf.Min(bounds.width / texture.width, bounds.height / texture.height);
            float w = texture.width * scale, h = texture.height * scale;
            GUI.DrawTexture(new Rect(bounds.center.x - w/2, bounds.center.y - h/2, w, h), texture);
        }

        private bool TryDrawFrame(int[] binding, Rect bounds)
        {
            try
            {
                int descriptor = binding[0], index = binding[1];
                var sprite = runtime.Visuals.Sprite(descriptor);
                var logical = sprite.Frames[index];
                int[] crop = sprite.Rectangles[logical[0]];
                int transform = Orphan3Compositor.MapTransform(logical[1]);
                var part = new Orphan3DrawPart
                {
                    Frame = index, Transform = transform,
                    SourceX = crop[0], SourceY = crop[1], SourceWidth = crop[2], SourceHeight = crop[3],
                    Width = transform >= 4 ? crop[3] : crop[2], Height = transform >= 4 ? crop[2] : crop[3]
                };
                var texture = Frame(descriptor, sprite, part);
                if (texture == null) return false;
                DrawFittedTexture(texture, bounds);
                return true;
            }
            catch (Exception ex)
            {
                string message = "UI frame: " + ex.Message;
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
                return false;
            }
        }

        private int[][] TryNativeMapGrid(string key)
        {
            try
            {
                var rows = runtime.Tables.Matrix("GameMidlet." + key + ".[[B");
                return rows.Length > 0 && rows.Any(r => r.Length > 0) ? rows : null;
            }
            catch (Exception ex)
            {
                string message = "Map tile grid: " + ex.Message;
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
                return null;
            }
        }

        private bool TryDrawPhone(Rect bounds)
        {
            // Explicitly identified by the user. Preserve the working keypad input
            // until the native button rectangles and display layers are traced.
            try
            {
                var frame = runtime.Assets.PhonePreview();
                if (frame != null && TryDrawFrame(frame,bounds)) return true;
            }
            catch (Exception ex)
            {
                string message = "Phone sprite: " + ex.Message;
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
            }
            if (!TryAtlas(Orphan3AssetCatalog.PhonePng, out var texture)) return false;
            DrawFittedTexture(texture,bounds);
            return true;
        }

        private const int BagDescriptor = 0x010001af, BagAnimation = 0x0100006d;
        private bool BagIconAvailable(int item)
        {
            try
            {
                var itemIds = runtime.Tables.Vector("k.b.[I");
                int group = item == 6 || item == 114
                    ? Array.IndexOf(itemIds, item)
                    : Orphan3Descriptions.IconGroup(itemIds, item);
                var sprite = runtime.Visuals.Sprite(BagDescriptor);
                var animation = runtime.Visuals.Animation(BagAnimation);
                return group >= 0 && group < animation.Groups.Length && animation.Groups[group].Frames.Length > 0 && TryAtlas(sprite.PngId,out _);
            }
            catch (Exception) { return false; }
        }

        private void DrawBagIcon(int item, Rect bounds)
        {
            if (!BagIconAvailable(item)) return;
            try
            {
                int group = Orphan3Descriptions.IconGroup(runtime.Tables.Vector("k.b.[I"), item);
                var sprite = runtime.Visuals.Sprite(BagDescriptor);
                var commands = Orphan3Compositor.Compose(new Orphan3SceneLayer { Descriptor=BagDescriptor, Animation=BagAnimation },
                    sprite,runtime.Visuals.Animation(BagAnimation),group,true);
                if (commands.Count == 0) return;
                int left = commands.Min(c=>c.X), top = commands.Min(c=>c.Y);
                int w = commands.Max(c=>c.X+c.Width)-left, h = commands.Max(c=>c.Y+c.Height)-top;
                if (w <= 0 || h <= 0) return;
                float scale = Mathf.Min(bounds.width/w,bounds.height/h);
                Vector2 origin = bounds.center - new Vector2(w*scale/2,h*scale/2);
                foreach (var part in commands)
                {
                    var texture = Frame(BagDescriptor,sprite,part);
                    if (texture != null) GUI.DrawTexture(new Rect(origin.x+(part.X-left)*scale,origin.y+(part.Y-top)*scale,part.Width*scale,part.Height*scale),texture);
                }
            }
            catch (Exception ex)
            {
                string message = "Inventory art: " + ex.Message;
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
            }
        }

        private void DrawAssetInspector(float x, float height)
        {
            var catalog = runtime.Assets;
            int nextFilter = GUI.SelectionGrid(new Rect(x,27,252,24),assetFilter,new[] {"Phone","Map","Picture","All"},4);
            if (nextFilter != assetFilter) { assetFilter=nextFilter; assetIndex=assetFrame=0; }
            var list = catalog.Entries.Where(e=>assetFilter==3 || (assetFilter==2 ? e.Evidence=="Picture initializer" : e.Png==(assetFilter==0 ? Orphan3AssetCatalog.PhonePng : Orphan3AssetCatalog.MapTilePng))).ToArray();
            if (list.Length > 0)
            {
                assetIndex = Mathf.Clamp(assetIndex,0,list.Length-1);
                var entry=list[assetIndex];
                if (FlatButton(new Rect(x,54,42,24),"<")) { assetIndex=Mathf.Max(0,assetIndex-1); assetFrame=0; }
                if (FlatButton(new Rect(x+210,54,42,24),">")) { assetIndex=Mathf.Min(list.Length-1,assetIndex+1); assetFrame=0; }
                GUI.Label(new Rect(x+45,54,162,24),$"{entry.Descriptor:x8} / {entry.Png:x8}",new GUIStyle(GUI.skin.label){fontSize=10});
                assetFrame=Mathf.Clamp(assetFrame,0,entry.FrameCount-1);
                float available=Mathf.Max(75,height-265);
                if (TryAtlas(entry.Png,out var sheet)) DrawFittedTexture(sheet,new Rect(x,82,122,available));
                TryDrawFrame(new[]{entry.Descriptor,assetFrame},new Rect(x+128,82,124,available));
                float y=82+available;
                if (FlatButton(new Rect(x,y,42,23),"<")) assetFrame=Mathf.Max(0,assetFrame-1);
                if (FlatButton(new Rect(x+210,y,42,23),">")) assetFrame=Mathf.Min(entry.FrameCount-1,assetFrame+1);
                GUI.Label(new Rect(x+46,y,162,23),$"Frame {assetFrame}/{entry.FrameCount-1}");
                if (entry.Png==Orphan3AssetCatalog.PhonePng && FlatButton(new Rect(x,y+25,252,23),"Use as phone preview")) catalog.Bind("phone",entry.Descriptor,assetFrame);
                if (entry.Png==Orphan3AssetCatalog.MapTilePng)
                {
                    if (FlatButton(new Rect(x,y+25,26,23),"-")) assetMapCode=Mathf.Max(0,assetMapCode-1);
                    GUI.Label(new Rect(x+29,y+25,36,23),assetMapCode.ToString());
                    if (FlatButton(new Rect(x+65,y+25,26,23),"+")) assetMapCode=Mathf.Min(127,assetMapCode+1);
                    if (FlatButton(new Rect(x+95,y+25,157,23),"Bind tile code")) catalog.Bind("map."+assetMapCode,entry.Descriptor,assetFrame);
                }
                GUI.Label(new Rect(x,y+50,252,40),entry.Evidence,new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=10});
            }
            else GUI.Label(new Rect(x,56,252,60),"No validated descriptor for this atlas. See asset_catalog.csv.",new GUIStyle(GUI.skin.label){wordWrap=true});
            if (FlatButton(new Rect(x,height-54,252,24),"Back to scene diagnostics")) assetInspector=false;
            if (FlatButton(new Rect(x,height-26,252,24),"Clean view (F8)")) ToggleDiagnostics();
        }
    }
}
