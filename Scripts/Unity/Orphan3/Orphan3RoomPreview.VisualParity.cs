using System;
using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private bool showCombatHitboxes, visualInspector;
        // Atlas roles are adjustable until the original character/selection
        // loader branches have been confirmed in a reference capture.
        private bool swapCursorCharacters;
        private int cursorIdleFrame, cursorFocusFrame = 1;
        private const string StairFrameKey = "SilentHillPort.sh3.StairFrame.v2.";

        private static string StairPreference(bool alternate, bool up)
        {
            return StairFrameKey + (alternate ? "3a." : "3e.") + (up ? "up" : "down");
        }

        private int StairFrame(bool alternate, bool up)
        {
            return Mathf.Clamp(PlayerPrefs.GetInt(StairPreference(alternate, up), up ? 9 : 7), 0, 30);
        }
        private int selectionBaseFrame, selectionEyeFrame = 1, selectionItemFrame = 3, selectionHandFrame = 2;
        private bool showNativeSelector = true, showNativeCursor = true;

        private const float DialogueTextInset = 22f;

        private static GUIStyle FixedInk(GUIStyle source, Color ink)
        {
            var style = new GUIStyle(source);
            style.normal.textColor = style.hover.textColor = style.active.textColor = style.focused.textColor = ink;
            style.onNormal.textColor = style.onHover.textColor = style.onActive.textColor = style.onFocused.textColor = ink;
            return style;
        }

        private static GUIStyle NoHoverText(GUIStyle source) => FixedInk(source, source.normal.textColor);
        private bool FlatButton(Rect bounds, string text) => FlatButton(bounds, new GUIContent(text));
        private bool FlatButton(Rect bounds, GUIContent content) => FlatButton(bounds, content, GUI.skin.button);
        private bool FlatButton(Rect bounds, GUIContent content, GUIStyle style)
        {
            bool clicked = diagnostics || !Notebook.Available
                ? PCGamepadInput.Button(bounds, content, NoHoverText(style))
                : NotebookButton(bounds, content, style);
            ObserveButtonAudio(bounds, content, clicked);
            return clicked;
        }

        private NotebookFrame notebookFrame;

        private NotebookFrame Notebook => notebookFrame ?? (notebookFrame =
            new NotebookFrame(i => UiFrame(0x010001b7, i)));

        private bool PanelButton(Rect bounds, string text)
        {
            bool clicked = !Notebook.Available
                ? PCGamepadInput.Button(bounds, text, FixedInk(GUI.skin.button, Color.black))
                : NotebookButton(bounds, new GUIContent(text), GUI.skin.button);
            ObserveButtonAudio(bounds, new GUIContent(text), clicked);
            return clicked;
        }

        private bool NotebookButton(Rect bounds, GUIContent content, GUIStyle source)
        {
            Color previous = GUI.contentColor;
            try
            {
                GUI.contentColor = Color.white;
                Notebook.Draw(bounds, true, GUI.enabled && bounds.Contains(PCGamepadInput.Position));
                bool clicked = PCGamepadInput.Button(bounds, new GUIContent("", content.tooltip), GUIStyle.none);
                if (Event.current.type == EventType.Repaint)
                {
                    var style = PanelText(source.fontSize > 0 ? source.fontSize : 11, TextAnchor.MiddleCenter);
                    style.padding = new RectOffset(3, 3, 1, 1);
                    style.wordWrap = true;
                    while (style.fontSize > 6 && style.CalcHeight(content, Mathf.Max(1, bounds.width - 6)) > bounds.height - 2)
                        style.fontSize--;
                    GUI.Label(bounds, content, style);
                }
                return clicked;
            }
            finally { GUI.contentColor = previous; }
        }

        private static GUIStyle PanelText(int size, TextAnchor align = TextAnchor.UpperLeft)
        {
            var style = new GUIStyle(GUI.skin.label) { fontSize = size, alignment = align, wordWrap = true };
            return FixedInk(style, Color.black);
        }

        private static GUIStyle PhoneText()
        {
            return FixedInk(new GUIStyle(GUI.skin.label) { fontSize = 12, alignment = TextAnchor.MiddleCenter }, Color.white);
        }

        private Texture2D UiFrame(int descriptor,int index)
        {
            try
            {
                var sprite=runtime.Visuals.Sprite(descriptor);
                var logical=sprite.Frames[index];
                var crop=sprite.Rectangles[logical[0]];
                int transform=Orphan3Compositor.MapTransform(logical[1]);
                return Frame(descriptor,sprite,new Orphan3DrawPart{Frame=index,Transform=transform,SourceX=crop[0],SourceY=crop[1],SourceWidth=crop[2],SourceHeight=crop[3],Width=transform>=4?crop[3]:crop[2],Height=transform>=4?crop[2]:crop[3]});
            }
            catch(Exception ex)
            {
                string message=$"UI {descriptor:x8}/{index}: {ex.Message}";
                if(errors.Add(message)) Debug.LogWarning("SH3 "+message);
                return null;
            }
        }
        private void DrawTiledPanel(Rect bounds)
        {
            Notebook.Draw(bounds);
        }

        private void DrawSessionCursor(Rect roomArt)
        {
            if (Event.current.type != EventType.Repaint) return;
            Vector2 mouse = PCGamepadInput.Position;
            Vector3 screenMouse = PCGamepadInput.MousePosition;
            bool inGameView = Application.isFocused && screenMouse.x >= 0 && screenMouse.x < Screen.width &&
                screenMouse.y >= 0 && screenMouse.y < Screen.height;
            bool inBag = inventoryOpen && !HasMessage && narrative < 0 && !mapOpen &&
                !puzzleDeath && runtime.State.PendingMode == 0 && runtime.State.BattlePending < 0;
            bool exploring = !Modal && !selectorOpen && roomArt.Contains(mouse);
            if (!showNativeCursor || !inGameView || title || diagnostics || selectorOptionsOpen || pauseOpen ||
                (!inBag && !exploring))
            {
                PCGamepadInput.RequestSystemCursor(true);
                return;
            }

            // Keep the offset tied to the actual atlas, even when F8 swaps characters.
            bool alternate = (runtime.State.Scenario == 2) ^ swapCursorCharacters;
            int descriptor = alternate ? 0x0100017b : 0x0100017d;
            int destination = inBag ? -1 : Orphan3Exploration.StairDestination(hovered);
            bool stairs = destination > 0;
            bool up = destination > runtime.State.Layout;
            bool pointer = stairs || inBag || hovered != null;
            int frame = stairs ? StairFrame(alternate, up) : pointer ? cursorFocusFrame : cursorIdleFrame;
            Texture2D texture = UiFrame(descriptor, frame);
            if (texture == null && stairs) texture = UiFrame(descriptor, cursorFocusFrame);
            if (texture == null && !inBag && frame != cursorIdleFrame)
            {
                texture = UiFrame(descriptor, cursorIdleFrame);
                pointer = false;
            }
            PCGamepadInput.RequestSystemCursor(texture == null);
            if (texture == null) return;

            // Offset is visual only. All hit tests continue to use the raw mouse.
            if (cursorSettings != null)
                mouse += cursorSettings.Orphan3CursorOffset(alternate, pointer);
            Color previous = GUI.color;
            try
            {
                GUI.color = Color.white;
                GUI.DrawTexture(CenteredRect(mouse, texture.width, texture.height), texture);
            }
            finally { GUI.color = previous; }
        }
        // The base frame is one composite, with Hand at upper-left, Eye in
        // the middle, and the backpack at lower-right.  The centers below
        // are normalized from the user's 0.3.5 screenshot, not the old SH1/2
        // cardinal layout. Keep painting and input in this same space.
        private Texture2D SelectorComposite()
        {
            if (UseSequelSelector) return sequelSelectorMenu;
            if (!showNativeSelector) return null;
            var texture = UiFrame(0x0100019c, selectionBaseFrame);
            return texture != null && texture.width >= 45 && texture.height >= 35 ? texture : null;
        }

        private static Rect CenteredRect(Vector2 center, float width, float height)
        {
            return new Rect(center.x - width / 2, center.y - height / 2, width, height);
        }

        private static Rect SelectorHit(Rect art, float x, float y)
        {
            // Three disjoint horizontal bands, with vertical extents following
            // the diagonal. Rectangular hit areas include the full round icon.
            return CenteredRect(new Vector2(art.x + art.width * x, art.y + art.height * y),
                art.width * .32f, art.height * .62f);
        }

        private void SelectorLayout(Texture2D sheet, float w, float h,
            out Rect art, out Rect eye, out Rect item, out Rect hand)
        {
            if (UseSequelSelector && sheet == sequelSelectorMenu)
            {
                LayoutSequelSelector(w, h, out art, out eye, out item, out hand);
            }
            else if (sheet == null)
            {
                // Text fallback: preserve the same left/center/right actions.
                Vector2 c = new Vector2(Mathf.Clamp(selectorOrigin.x, 68, w - 68),
                    Mathf.Clamp(selectorOrigin.y, 65, h - 62));
                art = CenteredRect(c, 132, 62);
                hand = CenteredRect(c + new Vector2(-44, -16), 42, 22);
                eye = CenteredRect(c, 42, 22);
                item = CenteredRect(c + new Vector2(44, 16), 42, 22);
            }
            else
            {
                float scale = Mathf.Min(1f, (w - 8) / sheet.width, (h - 68) / sheet.height);
                float aw = sheet.width * scale, ah = sheet.height * scale;
                Vector2 c = new Vector2(Mathf.Clamp(selectorOrigin.x, 4 + aw / 2, w - 4 - aw / 2),
                    Mathf.Clamp(selectorOrigin.y, 34 + ah / 2, h - 30 - ah / 2));
                art = CenteredRect(c, aw, ah);
                hand = SelectorHit(art, .17f, .30f);
                eye = SelectorHit(art, .50f, .50f);
                item = SelectorHit(art, .83f, .75f);
            }
        }

        private void DrawNativeSelector(Texture2D sheet, Rect art, Rect eye, Rect item, Rect hand, Vector2 mouse)
        {
            if (Event.current.type != EventType.Repaint) return;
            if (UseSequelSelector && sheet == sequelSelectorMenu)
            {
                DrawSequelSelector(art, eye, item, hand, mouse);
                return;
            }
            GUI.DrawTexture(art, InterfacePalette.TextureFor(sheet));
            int index = hand.Contains(mouse) ? selectionHandFrame : eye.Contains(mouse) ? selectionEyeFrame : item.Contains(mouse) ? selectionItemFrame : -1;
            if (index < 0) return;
            Rect hit = hand.Contains(mouse) ? hand : eye.Contains(mouse) ? eye : item;
            var highlight = UiFrame(0x0100019c, index);
            if (highlight == null || highlight.width >= sheet.width)
            {
                Outline(hit);
                return;
            }
            float scale = art.width / sheet.width;
            Vector2 center = hit.center;
            if (hand.Contains(mouse)) center += new Vector2(scale, -scale);
            else if (item.Contains(mouse)) center += new Vector2(-scale, -scale);
            GUI.DrawTexture(CenteredRect(center, highlight.width * scale, highlight.height * scale), highlight);
        }

        private Texture2D InventoryButtonIcon()
        {
            // Same selected backpack frame as the live selector; the F8
            // role adjustment also updates this HUD icon automatically.
            var texture = UiFrame(0x0100019c, selectionItemFrame);
            var composite = UiFrame(0x0100019c, selectionBaseFrame);
            return texture != null && selectionItemFrame != selectionBaseFrame &&
                (composite == null ? texture.width < 45 : texture.width < composite.width) ? texture : null;
        }

        private void DrawVisualInspector(float x,float h)
        {
            showNativeSelector=PCGamepadInput.Toggle(new Rect(x,26,250,23),showNativeSelector,"Original selector atlas");
            showNativeCursor=PCGamepadInput.Toggle(new Rect(x,51,250,23),showNativeCursor,"Original cursor atlas");
            swapCursorCharacters=PCGamepadInput.Toggle(new Rect(x,76,250,23),swapCursorCharacters,"Swap character cursor atlases");
            showCombatHitboxes=PCGamepadInput.Toggle(new Rect(x,101,250,23),showCombatHitboxes,"Show combat weak-point hitboxes");
            int Step(int value,int count,string label,float y)
            {
                GUI.Label(new Rect(x,y,166,22),label+": "+value);
                if(FlatButton(new Rect(x+170,y,36,22),"<")) value=(value+count-1)%count;
                if(FlatButton(new Rect(x+210,y,36,22),">")) value=(value+1)%count;
                return value;
            }
            cursorIdleFrame=Step(cursorIdleFrame,31,"Cursor idle",130);
            cursorFocusFrame=Step(cursorFocusFrame,31,"Cursor focus",155);
            selectionBaseFrame=Step(selectionBaseFrame,4,"Selector base",180);
            selectionEyeFrame=Step(selectionEyeFrame,4,"Eye",205);
            selectionItemFrame=Step(selectionItemFrame,4,"Item",230);
            selectionHandFrame=Step(selectionHandFrame,4,"Hand",255);
            bool alternate = (runtime.State.Scenario == 2) ^ swapCursorCharacters;
            int stairDown = StairFrame(alternate, false);
            int stairUp = StairFrame(alternate, true);
            int nextDown = Step(stairDown, 31, "Stairs down", 385);
            int nextUp = Step(stairUp, 31, "Stairs up", 410);
            if (stairDown != nextDown || stairUp != nextUp)
            {
                PlayerPrefs.SetInt(StairPreference(alternate, false), nextDown);
                PlayerPrefs.SetInt(StairPreference(alternate, true), nextUp);
                PlayerPrefs.Save();
            }
            if(Event.current.type==EventType.Repaint)
            {
                DrawFittedTexture(UiFrame(alternate ? 0x0100017b : 0x0100017d, nextDown), new Rect(x + 130, 350, 55, 34));
                DrawFittedTexture(UiFrame(alternate ? 0x0100017b : 0x0100017d, nextUp), new Rect(x + 190, 350, 55, 34));
                DrawFittedTexture(UiFrame(0x0100019c,selectionBaseFrame),new Rect(x,282,112,65));
                DrawFittedTexture(UiFrame(0x0100019c,selectionHandFrame),new Rect(x,350,38,34));
                DrawFittedTexture(UiFrame(0x0100019c,selectionEyeFrame),new Rect(x+42,350,38,34));
                DrawFittedTexture(UiFrame(0x0100019c,selectionItemFrame),new Rect(x+84,350,38,34));
                int descriptor=((runtime.State.Scenario==2)^swapCursorCharacters)?0x0100017b:0x0100017d;
                DrawFittedTexture(UiFrame(descriptor,cursorIdleFrame),new Rect(x+118,282,50,65));
                DrawFittedTexture(UiFrame(descriptor,cursorFocusFrame),new Rect(x+174,282,50,65));
            }
            if(FlatButton(new Rect(x,h-30,252,24),"Back to diagnostics")) visualInspector=false;
        }
    }
}
