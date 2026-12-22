using System;
using System.Collections.Generic;
using UnityEngine;

namespace SilentHillPort.Unity
{
    // Assemble the existing frame tiles into one texture before GUI scaling.
    // No source texture or on-disk replacement is modified.
    internal sealed class SeamlessInterfaceFrame : IDisposable
    {
        private sealed class Tile
        {
            public readonly int Width, Height, LogicalWidth, LogicalHeight;
            private readonly Color32[] pixels;
            private readonly bool[] exterior;
            public Tile(Texture2D source, int w, int h, int cornerX=-1, int cornerY=-1)
            {
                Width=source.width;Height=source.height;
                LogicalWidth=Mathf.Max(1,w);LogicalHeight=Mathf.Max(1,h);
                pixels=source.GetPixels32();
                if(cornerX>=0&&cornerY>=0)exterior=MaskExterior(cornerX,cornerY);
            }
            private bool[] MaskExterior(int cx,int cy)
            {
                // Flood only the near-white/transparent area connected to the
                // outward corner. Reject large regions (e.g. a plain white mod).
                int sx=cx==0?0:Width-1, sy=cy==0?0:Height-1;
                var mask=new bool[pixels.Length];
                var queue=new Queue<int>();
                bool ExteriorPixel(int index)
                {
                    var p=pixels[index];
                    return p.a<=8 || p.r>=245&&p.g>=245&&p.b>=245;
                }
                void Add(int x,int y)
                {
                    if(x<0||x>=Width||y<0||y>=Height)return;
                    int index=(Height-1-y)*Width+x;
                    if(mask[index]||!ExteriorPixel(index))return;
                    mask[index]=true;queue.Enqueue(index);
                }
                Add(sx,sy);
                int count=0;
                while(queue.Count>0)
                {
                    int index=queue.Dequeue();count++;
                    int x=index%Width,y=Height-1-index/Width;
                    Add(x-1,y);Add(x+1,y);Add(x,y-1);Add(x,y+1);
                }
                // The exterior corner should not connect to the inner paper.
                // Preserve ambiguous or heavily customized tiles unchanged.
                if(count>Mathf.Max(1,pixels.Length*.4f))return null;
                int innerX=cx==0?Width-1:0,innerY=cy==0?Height-1:0;
                for(int y=0;y<Height;y++)if(mask[(Height-1-y)*Width+innerX])return null;
                for(int x=0;x<Width;x++)if(mask[(Height-1-innerY)*Width+x])return null;
                return mask;
            }
            public Color32 Pixel(float u,float v,bool mirror,out bool clear)
            {
                int x=Mathf.Clamp(Mathf.FloorToInt(u*Width),0,Width-1);
                if(mirror)x=Width-1-x;
                int y=Mathf.Clamp(Mathf.FloorToInt(v*Height),0,Height-1);
                int index=(Height-1-y)*Width+x;
                clear=exterior!=null&&exterior[index];
                return pixels[index];
            }
        }

        private readonly Tile tl,tr,bl,br,top,bottom,left,right;
        private readonly float density;
        private readonly Dictionary<(int,int,bool,Color32),Texture2D> cache=new Dictionary<(int,int,bool,Color32),Texture2D>();
        public bool Available { get; }
        public SeamlessInterfaceFrame(Dictionary<string,Texture2D> images,Func<Texture,int> w,Func<Texture,int> h)
        {
            Tile Load(string id,int cx=-1,int cy=-1)
            {
                if(!images.TryGetValue(id,out var t)||t==null||!t.isReadable)return null;
                return new Tile(t,w(t),h(t),cx,cy);
            }
            tl=Load("corner_top_left",0,0);tr=Load("corner_top_right",1,0);
            bl=Load("corner_bottom_left",0,1);br=Load("corner_bottom_right",1,1);
            top=Load("border_top");bottom=Load("border_bottom");left=Load("border_left");right=Load("border_right");
            Available=tl!=null&&tr!=null&&bl!=null&&br!=null&&top!=null&&bottom!=null&&left!=null&&right!=null;
            density=1;
            if(Available)
                foreach(var tile in new[]{tl,tr,bl,br,top,bottom,left,right})
                    density=Mathf.Min(4,Mathf.Max(density,Mathf.Max((float)tile.Width/tile.LogicalWidth,(float)tile.Height/tile.LogicalHeight)));
        }
        public void Draw(Rect rect, Color32 center,bool symmetric)
        {
            if(Event.current.type!=EventType.Repaint||rect.width<=0||rect.height<=0)return;
            int w=Mathf.Max(1,Mathf.RoundToInt(rect.width)),h=Mathf.Max(1,Mathf.RoundToInt(rect.height));
            var key=(w,h,symmetric,center);
            if(!cache.TryGetValue(key,out var texture))
            {
                if(cache.Count>=96)Dispose();
                texture=Build(w,h,center,symmetric);
                cache.Add(key,texture);
            }
            Color old=GUI.color;
            GUI.color=new Color(1,1,1,old.a);
            GUI.DrawTexture(rect,InterfacePalette.TextureFor(texture));
            GUI.color=old;
        }
        private Texture2D Build(int width,int height,Color32 center,bool symmetric)
        {
            float d=Mathf.Min(density,Mathf.Min(2048f/width,2048f/height));
            int w=Mathf.Max(1,Mathf.RoundToInt(width*d)),h=Mathf.Max(1,Mathf.RoundToInt(height*d));
            var output=new Color32[w*h];
            for(int i=0;i<output.Length;i++)output[i]=center;
            Tile a=symmetric?tr:tl,b=tr,c=symmetric?br:bl,e=br,l=symmetric?right:left;
            // Round all shared boundaries once, eliminating fractional gaps.
            float k=Mathf.Min(1,Mathf.Min(width/(float)(Mathf.Max(a.LogicalWidth,c.LogicalWidth)+Mathf.Max(b.LogicalWidth,e.LogicalWidth)+4),
                height/(float)(Mathf.Max(a.LogicalHeight,b.LogicalHeight)+Mathf.Max(c.LogicalHeight,e.LogicalHeight)+4)));
            int Size(int n)=>Mathf.Max(1,Mathf.RoundToInt(n*k*d));
            int aw=Mathf.Min(w/2,Size(a.LogicalWidth)),bw=Mathf.Min(w-aw,Size(b.LogicalWidth)),
                cw=Mathf.Min(w/2,Size(c.LogicalWidth)),ew=Mathf.Min(w-cw,Size(e.LogicalWidth));
            int ah=Mathf.Min(h/2,Size(a.LogicalHeight)),bh=Mathf.Min(h/2,Size(b.LogicalHeight)),
                ch=Mathf.Min(h-ah,Size(c.LogicalHeight)),eh=Mathf.Min(h-bh,Size(e.LogicalHeight));
            void Paint(Tile tile,int x,int y,int rw,int rh,bool mirror,bool tileX=false,bool tileY=false)
            {
                if(rw<=0||rh<=0)return;
                int tw=tileX?Size(tile.LogicalWidth):rw,th=tileY?Size(tile.LogicalHeight):rh;
                for(int yy=0;yy<rh&&y+yy<h;yy++)for(int xx=0;xx<rw&&x+xx<w;xx++)
                {
                    if(x+xx<0||y+yy<0)continue;
                    var pixel=tile.Pixel(((xx%tw)+.5f)/tw,((yy%th)+.5f)/th,mirror,out bool clear);
                    int index=(h-1-y-yy)*w+x+xx;
                    output[index]=clear?new Color32(0,0,0,0):Over(output[index],pixel);
                }
            }
            Paint(top,aw,0,w-aw-bw,Mathf.Min(h,Size(top.LogicalHeight)),false,true);
            int bottomHeight=Mathf.Min(h,Size(bottom.LogicalHeight));
            Paint(bottom,cw,h-bottomHeight,w-cw-ew,bottomHeight,false,true);
            Paint(l,0,ah,Mathf.Min(w,Size(l.LogicalWidth)),h-ah-ch,symmetric,false,true);
            int rw=Mathf.Min(w,Size(right.LogicalWidth));
            Paint(right,w-rw,bh,rw,h-bh-eh,false,false,true);
            Paint(a,0,0,aw,ah,symmetric);
            Paint(b,w-bw,0,bw,bh,false);
            Paint(c,0,h-ch,cw,ch,symmetric);
            Paint(e,w-ew,h-eh,ew,eh,false);
            var texture=new Texture2D(w,h,TextureFormat.RGBA32,false){filterMode=FilterMode.Point,wrapMode=TextureWrapMode.Clamp,hideFlags=HideFlags.HideAndDontSave};
            texture.SetPixels32(output);texture.Apply(false,false);
            return texture;
        }
        private static Color32 Over(Color32 back,Color32 front)
        {
            int a=front.a,b=255-a;
            return new Color32((byte)((front.r*a+back.r*b+127)/255),
                (byte)((front.g*a+back.g*b+127)/255),(byte)((front.b*a+back.b*b+127)/255),255);
        }
        public void Dispose()
        {
            // The palette cache can contain derived copies of these textures.
            if(cache.Count>0)InterfacePalette.Clear();
            foreach(var texture in cache.Values)if(texture!=null)UnityEngine.Object.Destroy(texture);
            cache.Clear();
        }
    }
}
