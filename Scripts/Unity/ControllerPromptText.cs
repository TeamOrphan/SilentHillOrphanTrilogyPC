using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SilentHillPort.Unity
{
    // Only display-resolved localization overrides contain these private tokens.
    // The ordinary string formatter still emits plain text for script logic,
    // item names, tooltips, logs, and other non-dialogue consumers.
    internal static class ControllerPromptText
    {
        private const int FirstToken=0xE100;
        private static readonly int GlyphCount=Enum.GetValues(typeof(PadGlyph)).Length;
        internal static string Token(PadGlyph role)=>((char)(FirstToken+(int)role)).ToString();
        private static bool IsGlyph(char c)=>c>=FirstToken&&c<FirstToken+GlyphCount;
        private static PadGlyph Glyph(char c)=>(PadGlyph)(c-FirstToken);
        internal static bool HasGlyphs(string text)
        {
            if(text!=null)foreach(char c in text)if(IsGlyph(c))return true;
            return false;
        }

        internal static string Format(string text)
        {
            if(text==null)return null;
            if(!PCGamepadInput.Active)return PCKeyBindings.Format(text);
            string select=PCGamepadInput.PlayStation?Token(PadGlyph.Touchpad)+" / "+Token(PadGlyph.Select):Token(PadGlyph.Select);
            text=text.Replace("{Inventory}",select)
                .Replace("{EquipWeapon}",Token(PadGlyph.LeftTrigger))
                .Replace("{EquipOrUse}",Token(PadGlyph.West)).Replace("{UseItem}",Token(PadGlyph.West))
                .Replace("{Reload}",Token(PadGlyph.RightShoulder)).Replace("{FirstAid}",Token(PadGlyph.LeftShoulder))
                .Replace("{Map}",Token(PadGlyph.North)).Replace("{Continue}",Token(PadGlyph.South)).Replace("{Confirm}",Token(PadGlyph.South))
                .Replace("{Back}",Token(PadGlyph.East)).Replace("{PrimaryClick}",Token(PadGlyph.South)).Replace("{SecondaryClick}",Token(PadGlyph.East))
                .Replace("{Menu}",Token(PadGlyph.Start)).Replace("{FireTrigger}",Token(PadGlyph.RightTrigger))
                .Replace("{Cursor}",Token(PadGlyph.RightStick))
                .Replace("{Up}",Token(PadGlyph.DpadUp)).Replace("{Right}",Token(PadGlyph.DpadRight))
                .Replace("{Down}",Token(PadGlyph.DpadDown)).Replace("{Left}",Token(PadGlyph.DpadLeft));
            // Explicit physical-control tokens for modders. The plain formatter
            // expands them to labels even outside the icon renderer.
            if(text.Contains("{Pad:"))
                foreach(PadGlyph role in Enum.GetValues(typeof(PadGlyph)))
                    text=text.Replace("{Pad:"+role+"}",Token(role));
            return PCKeyBindings.Format(text);
        }

        private sealed class Part
        {
            public string Text;
            public PadGlyph? Role;
            public float Width;
        }
        private sealed class Line
        {
            public readonly List<Part> Parts=new List<Part>();
            public float Width;
        }

        private sealed class Layout
        {
            public readonly List<Line> Lines=new List<Line>();
            public readonly GUIStyle Style;
            public readonly float LineHeight,IconHeight,Width;
            private readonly float space;

            public Layout(string text,float width,GUIStyle source)
            {
                Style=new GUIStyle(source){alignment=TextAnchor.MiddleLeft,wordWrap=false,richText=false,padding=new RectOffset()};
                if(Style.fontSize<=0)Style.fontSize=11;
                LineHeight=Mathf.Max(Style.lineHeight,Style.fontSize+3);
                IconHeight=Mathf.Min(LineHeight-1,Style.fontSize+2);
                Width=Mathf.Max(1,width-source.padding.horizontal);
                space=Mathf.Max(Style.fontSize*.22f,Measure("a a")-Measure("aa"));
                Wrap(text.Replace("\\n","\n").Replace("\r\n","\n").Replace('\r','\n'));
            }

            private float Measure(string text)=>Style.CalcSize(new GUIContent(text)).x;
            private Part TextPart(string text)=>new Part{Text=text,Width=Measure(text)};
            private Part IconPart(char c)
            {
                var role=Glyph(c);
                return new Part{Role=role,Width=ControllerPromptAssets.Width(role,IconHeight)+2};
            }
            private Line Current=>Lines[Lines.Count-1];
            private void NewLine()=>Lines.Add(new Line());
            private void Append(Part p){Current.Parts.Add(p);Current.Width+=p.Width;}

            private void Word(List<Part> word,float leadingSpace)
            {
                if(word.Count==0)return;
                float size=0;foreach(var p in word)size+=p.Width;
                if(Current.Width>0&&Current.Width+leadingSpace+size>Width)NewLine();
                if(Current.Width>0&&leadingSpace>0)Append(new Part{Text="",Width=leadingSpace});
                foreach(var p in word)
                {
                    if(p.Width<=Width||p.Role.HasValue)
                    {
                        if(Current.Width>0&&Current.Width+p.Width>Width)NewLine();
                        if(p.Role.HasValue&&p.Width>Width)p.Width=Width;
                        Append(p);continue;
                    }
                    // Unusually long translated words must not extend under
                    // the scrollbar; split at Unicode text-element boundaries.
                    var e=StringInfo.GetTextElementEnumerator(p.Text);
                    string run="";
                    while(e.MoveNext())
                    {
                        string c=e.GetTextElement();
                        if(run.Length>0&&Current.Width+Measure(run+c)>Width)
                        {
                            Append(TextPart(run));NewLine();run="";
                        }
                        if(run.Length==0&&Current.Width>0&&Current.Width+Measure(c)>Width)NewLine();
                        run+=c;
                    }
                    if(run.Length>0)Append(TextPart(run));
                }
            }

            private void Wrap(string text)
            {
                NewLine();
                float leading=0;
                var word=new List<Part>();
                int i=0;
                while(i<text.Length)
                {
                    char c=text[i];
                    if(c=='\n'||char.IsWhiteSpace(c))
                    {
                        Word(word,leading);if(word.Count>0)leading=0;word.Clear();
                        if(c=='\n'){NewLine();leading=0;}
                        else leading+=space*(c=='\t'?4:1);
                        i++;continue;
                    }
                    if(IsGlyph(c)){word.Add(IconPart(c));i++;continue;}
                    int start=i;
                    while(i<text.Length&&!IsGlyph(text[i])&&!char.IsWhiteSpace(text[i]))i++;
                    word.Add(TextPart(text.Substring(start,i-start)));
                }
                Word(word,leading);
            }
            public float Height=>Lines.Count*LineHeight;

            public void Draw(Rect r,GUIStyle source)
            {
                float innerHeight=Mathf.Max(0,r.height-source.padding.vertical);
                bool middle=source.alignment==TextAnchor.MiddleLeft||source.alignment==TextAnchor.MiddleCenter||source.alignment==TextAnchor.MiddleRight;
                bool bottom=source.alignment==TextAnchor.LowerLeft||source.alignment==TextAnchor.LowerCenter||source.alignment==TextAnchor.LowerRight;
                bool center=source.alignment==TextAnchor.UpperCenter||source.alignment==TextAnchor.MiddleCenter||source.alignment==TextAnchor.LowerCenter;
                bool right=source.alignment==TextAnchor.UpperRight||source.alignment==TextAnchor.MiddleRight||source.alignment==TextAnchor.LowerRight;
                float y=r.y+source.padding.top+Mathf.Max(0,innerHeight-Height)*(bottom ? 1f : middle ? .5f : 0f);
                foreach(var line in Lines)
                {
                    float x=r.x+source.padding.left+Mathf.Max(0,Width-line.Width)*(right ? 1f : center ? .5f : 0f);
                    foreach(var part in line.Parts)
                    {
                        if(part.Role.HasValue)
                        {
                            float iconWidth=Mathf.Max(1,part.Width-2);
                            ControllerPromptAssets.Draw(new Rect(x+1,y+(LineHeight-IconHeight)/2,iconWidth,IconHeight),part.Role.Value);
                        }
                        else if(!string.IsNullOrEmpty(part.Text)) GUI.Label(new Rect(x,y,part.Width+1,LineHeight),part.Text,Style);
                        x+=part.Width;
                    }
                    y+=LineHeight;
                }
            }
        }
        private sealed class Cached
        {
            public string Text,Family;
            public float Width;
            public int Size,Padding,Revision;
            public Font Font;
            public FontStyle FontStyle;
            public bool Mono;
            public Color Ink;
            public Layout Layout;
        }
        private static readonly List<Cached> cache=new List<Cached>();
        private static Layout GetLayout(string text,float width,GUIStyle source)
        {
            var padding=source.padding;
            int padHash=(((padding.left*397+padding.right)*397+padding.top)*397+padding.bottom);
            string family=ControllerPromptAssets.Family;bool mono=ControllerPromptAssets.Monochrome;
            int revision=ControllerPromptAssets.Revision;
            Font font=source.font!=null?source.font:GUI.skin.font;
            for(int i=0;i<cache.Count;i++)
            {
                Cached c=cache[i];
                if(c.Text==text&&c.Width==width&&c.Font==font&&c.Size==source.fontSize&&c.FontStyle==source.fontStyle&&
                    c.Padding==padHash&&c.Family==family&&c.Mono==mono&&c.Revision==revision&&c.Ink==source.normal.textColor)
                    return c.Layout;
            }
            var layout=new Layout(text,width,source);
            if(cache.Count>=12)cache.RemoveAt(0);
            cache.Add(new Cached{Text=text,Width=width,Font=font,Size=source.fontSize,FontStyle=source.fontStyle,
                Padding=padHash,Family=family,Mono=mono,Revision=revision,Ink=source.normal.textColor,Layout=layout});
            return layout;
        }
        internal static float Height(string text,float width,GUIStyle source)
        {
            text=text??"";
            return HasGlyphs(text)?GetLayout(text,width,source).Height+source.padding.vertical:source.CalcHeight(new GUIContent(text),width);
        }
        internal static void Draw(Rect r,string text,GUIStyle source)
        {
            text=text??"";
            if(!HasGlyphs(text)){GUI.Label(r,text,source);return;}
            if(Event.current.type!=EventType.Repaint)return;
            var layout=GetLayout(text,r.width,source);
            GUI.BeginGroup(r);
            try{layout.Draw(new Rect(0,0,r.width,r.height),source);}
            finally{GUI.EndGroup();}
        }
    }
}
