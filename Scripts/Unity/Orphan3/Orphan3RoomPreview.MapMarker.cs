using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private readonly List<string> markerCandidates = new List<string>();
        private bool markerScanned, markerInspector;
        private int markerIndex = -1;
        private Texture2D mapMarkerTexture;
        private readonly Dictionary<int,Texture2D> rotatedMarkers = new Dictionary<int,Texture2D>();
        private string lastMarkerAudit;

        private const string OriginalMarker = "sh/gfx/transform0/i8.png";
        private const string OverrideMarker = "sh3/gfx/map_marker.png";

        private void DiscoverMapMarker()
        {
            if (markerScanned) return;
            markerScanned = true;
            // Both the confirmed SH1 sprite and its SH3 replacement face down.
            // Never guess a marker from unrelated legacy map graphics.
            foreach (string relative in new[] { OverrideMarker, OriginalMarker })
            {
                if (File.Exists(ResourceResolver.Resolve(runtime.DataRoot, relative)))
                    markerCandidates.Add(relative);
            }
            for (int i = 0; i < markerCandidates.Count; i++)
            {
                SelectMarker(i);
                if (mapMarkerTexture != null) break;
            }
        }

        private void SelectMarker(int index)
        {
            if (index < -1 || index >= markerCandidates.Count) return;
            Texture2D next = null;
            try
            {
                if (index >= 0)
                {
                    next = new Texture2D(2,2,TextureFormat.RGBA32,false);
                    if (!next.LoadImage(File.ReadAllBytes(ResourceResolver.Resolve(runtime.DataRoot, markerCandidates[index])))) throw new InvalidDataException("Invalid map marker PNG.");
                    if (!System.Array.Exists(next.GetPixels32(), pixel => pixel.a > 0)) throw new InvalidDataException("Map marker is fully transparent.");
                    next.filterMode = FilterMode.Point;
                    next.wrapMode = TextureWrapMode.Clamp;
                }
                ClearRotatedMarkers();
                if (mapMarkerTexture != null) Destroy(mapMarkerTexture);
                mapMarkerTexture = next;
                markerIndex = index;

            }
            catch (Exception ex)
            {
                if (next != null && next != mapMarkerTexture) Destroy(next);
                Debug.LogWarning("SH3 map marker: " + ex.Message);
            }
        }

        private void ClearRotatedMarkers()
        {
            foreach (var texture in rotatedMarkers.Values) if(texture != null) Destroy(texture);
            rotatedMarkers.Clear();
        }

        private Texture2D RotatedMarker(int facing)
        {
            if (mapMarkerTexture == null) return null;
            int angle=Orphan3MapLayout.MarkerRotation((facing%4+4)%4);
            if(angle==0) return mapMarkerTexture;
            if(rotatedMarkers.TryGetValue(angle,out var cached)) return cached;
            int w=mapMarkerTexture.width,h=mapMarkerTexture.height;
            int transform=angle==90?5:angle==180?3:6;
            int dw=angle==180?w:h,dh=angle==180?h:w;
            Color32[] source=mapMarkerTexture.GetPixels32(), pixels=new Color32[dw*dh];
            for(int y=0;y<h;y++) for(int x=0;x<w;x++)
            {
                Orphan3Compositor.TransformPixel(transform,w,h,x,y,out int dx,out int dy);
                pixels[(dh-1-dy)*dw+dx]=source[(h-1-y)*w+x];
            }
            var result=new Texture2D(dw,dh,TextureFormat.RGBA32,false);
            result.SetPixels32(pixels);
            result.Apply(false,true);
            result.filterMode=FilterMode.Point;
            result.wrapMode=TextureWrapMode.Clamp;
            rotatedMarkers.Add(angle,result);
            return result;
        }

        private void DrawPlayerMapMarker(Vector2 center, float size, int facing)
        {
            DiscoverMapMarker();
            // Use pre-rotated textures, not a GUI.matrix rotation inside a
            // clipped GUI group. Explicitly reset tint and disabled state.
            Color oldColor=GUI.color,oldContent=GUI.contentColor;
            bool oldEnabled=GUI.enabled;
            try
            {
                GUI.color=GUI.contentColor=Color.white;
                GUI.enabled=true;
                var texture=RotatedMarker(facing);
                if(texture==null) DrawMapMarker(center,size,facing);
                else DrawFittedTexture(texture,new Rect(center.x-size,center.y-size,2*size,2*size));
            }
            finally { GUI.color=oldColor; GUI.contentColor=oldContent; GUI.enabled=oldEnabled; }
        }

        private void AuditMapMarker(bool found,int floor,int row,int column,bool fallback)
        {
            var s=runtime.State;
            string entry=$"world={s.World} chapter={s.Scenario} layout={s.Layout} area={s.Area} event={s.Event} active={s.EventActive} facing={s.Facing} shown={mapFloor} found={found} resolved={floor}/{row}/{column} fallback={fallback} sprite={(mapMarkerTexture==null?"arrow":"i8/override")} tint={GUI.color}";
            if(entry==lastMarkerAudit) return;
            lastMarkerAudit=entry;
            try { File.AppendAllText(Path.Combine(runtime.LogDirectory,"map_marker_audit.txt"),entry+Environment.NewLine); }
            catch(IOException) { }
            catch(UnauthorizedAccessException) { }
        }

        private void DrawMarkerInspector(float x, float h)
        {
            DiscoverMapMarker();
            GUI.Label(new Rect(x,28,252,24), "Orphan 1 map marker (down-facing)");
            GUI.Label(new Rect(x,55,252,56), markerIndex < 0 ? "Fallback arrow — original marker unavailable." : markerCandidates[markerIndex], new GUIStyle(GUI.skin.label) { wordWrap=true });
            if (mapMarkerTexture != null) DrawFittedTexture(mapMarkerTexture,new Rect(x+88,112,76,76));
            if (FlatButton(new Rect(x,198,60,26),"<")) SelectMarker(markerIndex <= -1 ? markerCandidates.Count-1 : markerIndex-1);
            if (FlatButton(new Rect(x+192,198,60,26),">")) SelectMarker(markerIndex+1 >= markerCandidates.Count ? -1 : markerIndex+1);
            GUI.Label(new Rect(x+65,198,122,26), $"{markerIndex+1} / {markerCandidates.Count}");
            GUI.Label(new Rect(x,262,252,65), "Confirmed i8.png; optional sh3/gfx/map_marker.png replacement. Both must face down.",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=10});
            if (FlatButton(new Rect(x,h-52,252,24),"Back to diagnostics")) markerInspector=false;
        }
    }
}
