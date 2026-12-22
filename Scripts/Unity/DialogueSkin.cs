using System.Collections.Generic;
using UnityEngine;
using SilentHillPort.Core;
namespace SilentHillPort.Unity {
 internal sealed class DialogueSkin {
  readonly Dictionary<string,Texture2D> images;
  readonly NotebookFrame notebook;
  readonly SeamlessInterfaceFrame seamless;
  internal void Dispose()=>seamless?.Dispose();
  public bool UsesNotebook => notebook != null && notebook.Available;
  readonly System.Func<Texture,int> W,H; public DialogueSkin(Dictionary<string,Texture2D> images,System.Func<Texture,int> w,System.Func<Texture,int> h,NotebookFrame notebook=null,bool smoothNativeFrame=false){this.images=images;W=w;H=h;this.notebook=notebook;if(smoothNativeFrame&&!UsesNotebook)seamless=new SeamlessInterfaceFrame(images,w,h);}
  static int Setting(GameState state,string key,int fallback)=>state.Settings.TryGetValue(key,out var a)&&a.Length>0?ScriptValue.Int(a[0]):fallback;
  static Color ColorOf(int rgb)=>new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
  public GUIStyle Text(GameState state,bool speaker=false){var s=new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=11,fontStyle=speaker?FontStyle.Bold:FontStyle.Normal,padding=new RectOffset(0,0,0,0)};foreach(var stateStyle in new[]{s.normal,s.hover,s.active,s.focused,s.onNormal,s.onHover,s.onActive,s.onFocused})stateStyle.textColor=Color.black;return s;}
  public void Frame(Rect r,GameState state){if(UsesNotebook){notebook.Draw(r);return;}if(seamless!=null&&seamless.Available&&Setting(state,"s_useImageBorders",1)!=0){seamless.Draw(r,(Color32)ColorOf(Setting(state,"s_0",15393458)),false);return;}var old=GUI.color;GUI.color=InterfacePalette.Tint(ColorOf(Setting(state,"s_0",15393458)));GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
   if(Setting(state,"s_useImageBorders",1)!=0 && images.TryGetValue("corner_top_left",out var tl)&&images.TryGetValue("corner_top_right",out var tr)&&images.TryGetValue("corner_bottom_left",out var bl)&&images.TryGetValue("corner_bottom_right",out var br)&&images.TryGetValue("border_top",out var top)&&images.TryGetValue("border_bottom",out var bottom)&&images.TryGetValue("border_left",out var left)&&images.TryGetValue("border_right",out var right)){
    Tile(top,new Rect(r.x+W(tl),r.y,r.width-W(tl)-W(tr),H(top)),true);
    Tile(bottom,new Rect(r.x+W(bl),r.yMax-H(bottom),r.width-W(bl)-W(br),H(bottom)),true);
    Tile(left,new Rect(r.x,r.y+H(tl),W(left),r.height-H(tl)-H(bl)),false);
    Tile(right,new Rect(r.xMax-W(right),r.y+H(tr),W(right),r.height-H(tr)-H(br)),false);
    GUI.DrawTexture(new Rect(r.x,r.y,W(tl),H(tl)),InterfacePalette.TextureFor(tl));GUI.DrawTexture(new Rect(r.xMax-W(tr),r.y,W(tr),H(tr)),InterfacePalette.TextureFor(tr));GUI.DrawTexture(new Rect(r.x,r.yMax-H(bl),W(bl),H(bl)),InterfacePalette.TextureFor(bl));GUI.DrawTexture(new Rect(r.xMax-W(br),r.yMax-H(br),W(br),H(br)),InterfacePalette.TextureFor(br));
   }GUI.color=old;
  }
  public void SymmetricFrame(Rect r,GameState state,bool hovered=false){
   if(UsesNotebook){notebook.Draw(r,true,hovered);return;}
   if(seamless!=null&&seamless.Available){seamless.Draw(r,hovered?new Color32(219,167,25,255):(Color32)ColorOf(Setting(state,"s_0",15393458)),true);return;}
   var old=GUI.color;GUI.color=hovered?(Color)new Color32(219,167,25,255):InterfacePalette.Tint(ColorOf(Setting(state,"s_0",15393458)));GUI.DrawTexture(r,Texture2D.whiteTexture);GUI.color=Color.white;
   if(images.TryGetValue("corner_top_right",out var tr)&&images.TryGetValue("corner_bottom_right",out var br)&&images.TryGetValue("border_right",out var right)&&images.TryGetValue("border_top",out var top)&&images.TryGetValue("border_bottom",out var bottom)){
    // Scale the frame geometry uniformly for compact buttons; never omit borders solely due to size.
    float k=Mathf.Min(1f,Mathf.Min(r.width/(2f*Mathf.Max(W(tr),W(br))+4f),r.height/(H(tr)+H(br)+4f)));
    float tw=W(tr)*k,th=H(tr)*k,bw=W(br)*k,bh=H(br)*k,rw=W(right)*k;
    TileScaled(top,new Rect(r.x+tw,r.y,r.width-2*tw,H(top)*k),true,k,false);
    TileScaled(bottom,new Rect(r.x+bw,r.yMax-H(bottom)*k,r.width-2*bw,H(bottom)*k),true,k,false);
    TileScaled(right,new Rect(r.xMax-rw,r.y+th,rw,r.height-th-bh),false,k,false);
    TileScaled(right,new Rect(r.x,r.y+th,rw,r.height-th-bh),false,k,true);
    Mirror(new Rect(r.x,r.y,tw,th),tr);Mirror(new Rect(r.x,r.yMax-bh,bw,bh),br);
    GUI.DrawTexture(new Rect(r.xMax-tw,r.y,tw,th),InterfacePalette.TextureFor(tr));GUI.DrawTexture(new Rect(r.xMax-bw,r.yMax-bh,bw,bh),InterfacePalette.TextureFor(br));
   }else{
    GUI.color=InterfacePalette.Tint(new Color32(100,87,65,255));float t=1f;
    GUI.DrawTexture(new Rect(r.x,r.y,r.width,t),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(r.x,r.yMax-t,r.width,t),Texture2D.whiteTexture);
    GUI.DrawTexture(new Rect(r.x,r.y,t,r.height),Texture2D.whiteTexture);GUI.DrawTexture(new Rect(r.xMax-t,r.y,t,r.height),Texture2D.whiteTexture);
   }GUI.color=old;
  }
  void TileScaled(Texture2D t,Rect r,bool horizontal,float k,bool mirror){
   if(r.width<=0||r.height<=0||k<=0)return;
   GUI.BeginGroup(r);float length=horizontal?r.width:r.height,step=(horizontal?W(t):H(t))*k;
   for(float p=0;p<length;p+=step){var tile=new Rect(horizontal?p:0,horizontal?0:p,W(t)*k,H(t)*k);if(mirror)Mirror(tile,t);else GUI.DrawTexture(tile,InterfacePalette.TextureFor(t));}GUI.EndGroup();
  }
  static void Mirror(Rect r,Texture2D t){GUI.DrawTextureWithTexCoords(r,InterfacePalette.TextureFor(t),new Rect(1,0,-1,1));}
  void Tile(Texture2D t,Rect r,bool horizontal){if(r.width<=0||r.height<=0)return;GUI.BeginGroup(r);float length=horizontal?r.width:r.height;int step=horizontal?W(t):H(t);for(int p=0;p<length;p+=step)GUI.DrawTexture(new Rect(horizontal?p:0,horizontal?0:p,W(t),H(t)),InterfacePalette.TextureFor(t));GUI.EndGroup();}
 }
}
