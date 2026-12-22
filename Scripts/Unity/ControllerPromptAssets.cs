using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    // Physical controls, independent of controller branding or gameplay actions.
    internal enum PadGlyph
    {
        South, East, West, North, Select, Start, LeftShoulder, RightShoulder,
        LeftTrigger, RightTrigger, LeftStick, RightStick, LeftStickPress, RightStickPress,
        Dpad, DpadUp, DpadRight, DpadDown, DpadLeft, Touchpad
    }

    // Shared PC UI graphics, not game art. Resolve through the enabled mod order
    // and loose Overrides, regardless of the title's replacement-graphics setting.
    internal static class ControllerPromptAssets
    {
        private const string Preference = "SilentHillPort.Controller.";
        private static readonly string[] XboxFiles = {
            "A","B","X","Y","View","Menu","LB","RB","LT","RT","LS","RS","L3","R3",
            "Dpad","DpadUp","DpadRight","DpadDown","DpadLeft","Touchpad"
        };
        private static readonly string[] PSFiles = {
            "X","Circle","Square","Triangle","Share","Options","L1","R1","L2","R2","LS","RS","L3","R3",
            "Dpad","DpadUp","DpadRight","DpadDown","DpadLeft","Touchpad"
        };
        private static readonly string[] XboxLabels = {
            "A","B","X","Y","View","Menu","LB","RB","LT","RT","Left stick","Right stick","LS click","RS click",
            "D-pad","D-pad Up","D-pad Right","D-pad Down","D-pad Left","Touchpad"
        };
        private static readonly string[] PSLabels = {
            "Cross","Circle","Square","Triangle","Share","Options","L1","R1","L2","R2","Left stick","Right stick","L3","R3",
            "D-pad","D-pad Up","D-pad Right","D-pad Down","D-pad Left","Touchpad"
        };
        private static readonly Dictionary<string, Texture2D> textures = new Dictionary<string, Texture2D>();
        private static readonly List<string> families = new List<string>();
        private static readonly Dictionary<string, Dictionary<PadGlyph,string>> labels = new Dictionary<string, Dictionary<PadGlyph,string>>();
        private static string root;
        private static Texture2D circle;
        internal static int Revision {get;private set;}
        private static string ControllerPath => Path.Combine("shared","controller");

        internal static bool Monochrome => PlayerPrefs.GetInt(Preference+"PromptStyle",0)==1;
        internal static string StyleName => Monochrome ? "Monochrome" : "Colored";
        internal static void CycleStyle()
        {
            PlayerPrefs.SetInt(Preference+"PromptStyle",Monochrome?0:1); PlayerPrefs.Save();
        }
        internal static string CustomFamily
        {
            get
            {
                string name = PlayerPrefs.GetString(Preference+"CustomFamily","");
                return families.Contains(name)?name:null;
            }
        }
        internal static string IconName => CustomFamily ?? new[]{"Automatic","Xbox","PlayStation"}[PCGamepadInput.Icons];
        internal static string Family => CustomFamily ?? (PCGamepadInput.PlayStation?"PS":"Xbox");
        internal static void CycleFamily()
        {
            string custom=CustomFamily;
            int next=custom==null ? PCGamepadInput.Icons+1 : families.IndexOf(custom)+4;
            if(next>=families.Count+3) next=0;
            PlayerPrefs.SetInt(Preference+"Icons",next<3?next:0);
            PlayerPrefs.SetString(Preference+"CustomFamily",next>=3?families[next-3]:"");
            PlayerPrefs.Save();
        }

        private static bool SafeFamily(string name)
        {
            if(string.IsNullOrEmpty(name)||name.Length>40||name=="Automatic"||name=="Xbox"||name=="PS"||name=="PlayStation")return false;
            foreach(char c in name)if(!char.IsLetterOrDigit(c)&&c!='_'&&c!='-'&&c!=' ')return false;
            return name.Trim()==name;
        }

        internal static void Configure(string gameDataRoot)
        {
            foreach(var image in textures.Values)if(image!=null)UnityEngine.Object.Destroy(image);
            textures.Clear(); families.Clear(); labels.Clear(); Revision++;
            root=gameDataRoot;
            if(string.IsNullOrEmpty(root))return;
            try
            {
                Directory.CreateDirectory(Path.Combine(OverrideConfigurationInitializer.OverrideRoot(root),ControllerPath));
                // Low-priority labels are overwritten by higher priority ones below.
                var sources=new List<string>(ResourceResolver.OverrideCandidates(root,Path.Combine(ControllerPath,"families")));
                sources.Reverse();
                foreach(string source in sources)
                {
                    if(!Directory.Exists(source))continue;
                    foreach(string folder in Directory.GetDirectories(source))
                    {
                        string name=Path.GetFileName(folder);
                        if(!SafeFamily(name))continue;
                        if(!families.Contains(name))families.Add(name);
                        if(!labels.TryGetValue(name,out var names))labels[name]=names=new Dictionary<PadGlyph,string>();
                        string path=Path.Combine(folder,"labels.ini");
                        if(!File.Exists(path))continue;
                        try
                        {
                            if(new FileInfo(path).Length>65536)continue;
                            foreach(string line in File.ReadLines(path))
                            {
                                int eq=line.IndexOf('=');
                                if(eq<=0 || !Enum.TryParse(line.Substring(0,eq).Trim(),false,out PadGlyph role) || !Enum.IsDefined(typeof(PadGlyph),role))continue;
                                string value=line.Substring(eq+1).Trim();
                                if(value.Length>0&&value.Length<=36)names[role]=value;
                            }
                        }
                        catch(Exception ex){Debug.LogWarning("Controller label overrides unavailable: "+ex.Message);}
                    }
                }
                families.Sort(StringComparer.Ordinal);
            }
            catch(Exception ex){Debug.LogWarning("Controller override folders unavailable: "+ex.Message);}
        }

        internal static string Label(PadGlyph role)
        {
            string family=Family;
            int index=(int)role;
            if(labels.TryGetValue(family,out var names)&&names.TryGetValue(role,out var name))return name;
            return family=="PS"?PSLabels[index]:XboxLabels[index];
        }

        private static string RelativeStem(string family,PadGlyph role)
        {
            if(family=="Xbox"||family=="PS")
                return Path.Combine(ControllerPath,family+"_"+(family=="PS"?PSFiles: XboxFiles)[(int)role]);
            return Path.Combine(ControllerPath,"families",family,role.ToString());
        }

        private static Texture2D Load(string path,bool gray)
        {
            Texture2D texture=null;
            try
            {
                if(!File.Exists(path)||new FileInfo(path).Length>8*1024*1024)return null;
                byte[] data=File.ReadAllBytes(path);
                // PNG signature and IHDR dimensions; reject enormous or non-PNG files before decode.
                if(data.Length<24||data[0]!=137||data[1]!=80||data[2]!=78||data[3]!=71||data[4]!=13||data[5]!=10||data[6]!=26||data[7]!=10)return null;
                uint w=((uint)data[16]<<24)|((uint)data[17]<<16)|((uint)data[18]<<8)|data[19];
                uint h=((uint)data[20]<<24)|((uint)data[21]<<16)|((uint)data[22]<<8)|data[23];
                if(w==0||h==0||w>2048||h>2048)return null;
                texture=new Texture2D(2,2,TextureFormat.RGBA32,false);
                if(!texture.LoadImage(data,false))throw new InvalidDataException("PNG decode failed");
                if(gray)
                {
                    Color32[] pixels=texture.GetPixels32();
                    for(int i=0;i<pixels.Length;i++)
                    {
                        Color32 p=pixels[i];byte v=(byte)((p.r*30+p.g*59+p.b*11)/100);
                        pixels[i]=new Color32(v,v,v,p.a);
                    }
                    // PNG decoding can yield a different texture format; make
                    // the grayscale copy explicitly RGBA32 and preserve alpha.
                    var grayImage=new Texture2D(texture.width,texture.height,TextureFormat.RGBA32,false);
                    try { grayImage.SetPixels32(pixels);grayImage.Apply(false,true); }
                    catch { UnityEngine.Object.Destroy(grayImage);throw; }
                    UnityEngine.Object.Destroy(texture);texture=grayImage;
                }
                texture.hideFlags=HideFlags.HideAndDontSave;texture.filterMode=FilterMode.Bilinear;texture.wrapMode=TextureWrapMode.Clamp;
                return texture;
            }
            catch(Exception ex)
            {
                if(texture!=null)UnityEngine.Object.Destroy(texture);
                Debug.LogWarning("Controller prompt ignored ("+Path.GetFileName(path)+"): "+ex.Message);
                return null;
            }
        }

        private static Texture2D Get(PadGlyph role)
        {
            string family=Family;
            bool mono=Monochrome;
            string key=family+":"+role+":"+mono;
            if(textures.TryGetValue(key,out Texture2D image))return image;
            image=null;
            if(!string.IsNullOrEmpty(root))
            {
                string relative=RelativeStem(family,role);
                // Within each enabled mod/loose root, prefer the requested style.
                // Mono can use a desaturated copy of the colored/base image.
                foreach(string directory in ResourceResolver.OverrideRoots(root))
                {
                    string path=Path.Combine(directory,relative);
                    if(mono)image=Load(path+"_Mono.png",false);
                    if(image==null)image=Load(path+"_Colored.png",mono);
                    if(image==null)image=Load(path+".png",mono);
                    if(image!=null)break;
                }
            }
            textures[key]=image;
            return image;
        }

        internal static float Width(PadGlyph role,float height)
        {
            var image=Get(role);
            if(image!=null)return height*Mathf.Clamp(image.width/(float)image.height,.5f,3f);
            return height*((int)role<4?1f:role==PadGlyph.Touchpad||role==PadGlyph.Select||role==PadGlyph.Start?1.9f:1.4f);
        }

        private static Texture2D Circle()
        {
            if(circle!=null)return circle;
            const int n=64;
            circle=new Texture2D(n,n,TextureFormat.RGBA32,false);
            var pixels=new Color32[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float distance=new Vector2(x-(n-1)*.5f,y-(n-1)*.5f).magnitude;
                pixels[y*n+x]=new Color32(255,255,255,(byte)Mathf.RoundToInt(255*Mathf.Clamp01(n*.5f-distance)));
            }
            circle.hideFlags=HideFlags.HideAndDontSave;circle.SetPixels32(pixels);circle.Apply(false,true);circle.filterMode=FilterMode.Bilinear;circle.wrapMode=TextureWrapMode.Clamp;
            return circle;
        }

        private static Color FaceColor(PadGlyph role,bool ps)
        {
            switch(role)
            {
                case PadGlyph.South:return ps?new Color32(111,168,247,255):new Color32(36,137,72,255);
                case PadGlyph.East:return new Color32(218,64,65,255);
                case PadGlyph.West:return ps?new Color32(238,143,193,255):new Color32(32,116,202,255);
                default:return ps?new Color32(94,199,127,255):new Color32(237,188,35,255);
            }
        }

        private static void Segment(Vector2 from,Vector2 to,float t)
        {
            int steps=Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(from,to)/Mathf.Max(.5f,t*.6f)));
            for(int i=0;i<=steps;i++)
            {
                Vector2 p=Vector2.Lerp(from,to,i/(float)steps);
                GUI.DrawTexture(new Rect(p.x-t/2,p.y-t/2,t,t),Texture2D.whiteTexture);
            }
        }

        private static string ShortLabel(PadGlyph role)
        {
            string family=Family;
            if(labels.TryGetValue(family,out var names)&&names.TryGetValue(role,out var name))return name;
            if(role==PadGlyph.LeftStick)return "LS";
            if(role==PadGlyph.RightStick)return "RS";
            if(role==PadGlyph.Dpad)return "D-pad";
            if(role==PadGlyph.DpadUp)return "D ↑";
            if(role==PadGlyph.DpadRight)return "D →";
            if(role==PadGlyph.DpadDown)return "D ↓";
            if(role==PadGlyph.DpadLeft)return "D ←";
            if(role==PadGlyph.Touchpad)return "Touch";
            return Label(role);
        }

        internal static void Draw(Rect bounds,PadGlyph role)
        {
            if(Event.current.type!=EventType.Repaint)return;
            Color old=GUI.color,oldContent=GUI.contentColor;
            try
            {
                GUI.color=GUI.contentColor=Color.white;
                Texture2D image=Get(role);
                if(image!=null){GUI.DrawTexture(bounds,image,ScaleMode.ScaleToFit,true);return;}
                bool ps=Family=="PS", face=(int)role<4, mono=Monochrome;
                bool custom=CustomFamily!=null;
                Color dark=new Color32(42,42,42,255);
                GUI.color=face&&!ps&&!mono&&!custom?FaceColor(role,false):dark;
                GUI.DrawTexture(bounds,face?Circle():Texture2D.whiteTexture);
                Color ink=face&&ps&&!mono?FaceColor(role,true):face&&role==PadGlyph.North&&!ps&&!mono&&!custom?dark:Color.white;
                GUI.color=ink;
                if(face&&ps)
                {
                    float t=Mathf.Max(.8f,bounds.height*.10f), r=bounds.height*.25f;
                    Vector2 c=bounds.center;
                    Vector2 tl=c+new Vector2(-r,-r),tr=c+new Vector2(r,-r),bl=c+new Vector2(-r,r),br=c+new Vector2(r,r);
                    if(role==PadGlyph.South){Segment(tl,br,t);Segment(tr,bl,t);}
                    else if(role==PadGlyph.West){Segment(tl,tr,t);Segment(tr,br,t);Segment(br,bl,t);Segment(bl,tl,t);}
                    else if(role==PadGlyph.North){Vector2 top=c+new Vector2(0,-r);Segment(top,bl,t);Segment(bl,br,t);Segment(br,top,t);}
                    else
                    {
                        for(int i=0;i<28;i++)
                        {
                            float a=i*Mathf.PI*2/28;Vector2 p=c+new Vector2(Mathf.Cos(a)*r,Mathf.Sin(a)*r);
                            GUI.DrawTexture(new Rect(p.x-t/2,p.y-t/2,t,t),Texture2D.whiteTexture);
                        }
                    }
                    return;
                }
                GUI.color=Color.white;
                var style=new GUIStyle(GUI.skin.label){alignment=TextAnchor.MiddleCenter,padding=new RectOffset(),wordWrap=false,fontStyle=FontStyle.Bold,fontSize=Mathf.Max(5,Mathf.FloorToInt(bounds.height*.77f))};
                style.normal.textColor=ink;
                string text=ShortLabel(role);
                while(style.fontSize>4&&style.CalcSize(new GUIContent(text)).x>bounds.width-1)style.fontSize--;
                GUI.Label(bounds,text,style);
            }
            finally {GUI.color=old;GUI.contentColor=oldContent;}
        }
    }
}
