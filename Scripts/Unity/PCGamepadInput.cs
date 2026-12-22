using System;
using System.Collections.Generic;
using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.DualShock;
#endif

namespace SilentHillPort.Unity
{
    internal enum PadContext { Menu, Explore, Combat, Puzzle, Paper, Inventory, Map, Dialogue, Interaction, Confirmation, Elevator }

    // The legacy mouse/keyboard backend remains enabled. Gamepad uses Unity's
    // standardized layout when the Input System package is installed (Both).
    // Positions are game-window pixels, bottom-left origin, like Input.mousePosition.
    internal static class PCGamepadInput
    {
        private const string Prefix = "SilentHillPort.Controller.";
        internal static int Mode => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Mode",0),0,2);
        internal static int Icons => Mathf.Clamp(PlayerPrefs.GetInt(Prefix+"Icons",0),0,2);
        internal static float Sensitivity => Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"Speed",1),.25f,2);
        internal static float Deadzone => Mathf.Clamp(PlayerPrefs.GetFloat(Prefix+"Deadzone",.15f),.05f,.4f);
        internal static bool BackendAvailable {
            get {
#if ENABLE_INPUT_SYSTEM
                return true;
#else
                return false;
#endif
            }
        }
        internal static string ModeName => new[]{"Automatic","Mouse & Keyboard","Gamepad"}[Mode];
        internal static string IconName => ControllerPromptAssets.IconName;
        internal static void CycleMode() { PlayerPrefs.SetInt(Prefix+"Mode",(Mode+1)%3); PlayerPrefs.Save(); }
        internal static void CycleIcons() => ControllerPromptAssets.CycleFamily();
        internal static void SetSpeed(float value) { PlayerPrefs.SetFloat(Prefix+"Speed",value); PlayerPrefs.Save(); }
        internal static void SetDeadzone(float value) { PlayerPrefs.SetFloat(Prefix+"Deadzone",value); PlayerPrefs.Save(); }
        internal static bool Active {get;private set;}
        internal static bool Connected {get;private set;}
        internal static bool CursorMoved {get;private set;}
        internal static bool MenuPressed {get;private set;}
        internal static bool BackPressed {get;private set;}
        private static bool ps, lastPad, positioned, leftBlocked, dpadBlocked;
        private static int sampled=-1, consumed=-1, direction=-1, previousDirection=-1, interactionFocusFrame=-1;
        private static PadContext context;
        private static string menuContext;
        private static Vector2 cursor, previousLeft, previousRight, previousDpad;
        private static readonly Stack<Rect> clips = new Stack<Rect>();
        // Opt-in explicit viewport for scaled GUIs with nonzero group origins.
        // The virtual cursor is always in game-window pixels, not desktop/IMGUI
        // mouse coordinates. Track the same local origins used to draw controls.
        private static bool explicitViewport;
        private static Vector2 viewportOrigin, guiOffset;
        private static float viewportScale;
        private static readonly Stack<Vector2> guiOffsets = new Stack<Vector2>();

        internal static void SetGUIViewport(Vector2 screenTopLeft, float scale)
        {
            explicitViewport = scale > 0f;
            viewportOrigin = screenTopLeft;
            viewportScale = scale;
            guiOffset = Vector2.zero;
            guiOffsets.Clear();
        }

        private static Vector2 ScreenTopLeft(Vector2 screen) =>
            new Vector2(screen.x, Screen.height - screen.y);

        private static void PushGUIOffset(Vector2 offset)
        {
            if (!explicitViewport) return;
            guiOffsets.Push(guiOffset);
            guiOffset += offset;
        }

        private static void PopGUIOffset()
        {
            if (explicitViewport && guiOffsets.Count > 0) guiOffset = guiOffsets.Pop();
        }

        internal static void BeginGroup(Rect rect)
        {
            GUI.BeginGroup(rect);
            PushGUIOffset(rect.position);
        }

        internal static void EndGroup()
        {
            GUI.EndGroup();
            PopGUIOffset();
        }
        // Visibility intent is separate from physical cursor state. Never show
        // the OS pointer just to decide which virtual cursor to draw.
        private static bool nativePointerDrawn, systemCursorRequested = true;
        private static bool physicalMouseKnown;
        private static Vector2 previousPhysicalMouse;
        private static bool primary, secondary, held, released, inventory, equip, weaponTrigger, reload, aid, map;
        private static readonly List<Vector2> menuPoints = new List<Vector2>();
        private static readonly List<Vector2> drawPoints = new List<Vector2>();
#if ENABLE_INPUT_SYSTEM
        private static Gamepad device;
#endif
        internal static bool PlayStation => ControllerPromptAssets.CustomFamily == null && (Icons==2 || Icons==0 && ps);
        internal static string South => ControllerPromptAssets.Label(PadGlyph.South);
        internal static string East => ControllerPromptAssets.Label(PadGlyph.East);
        internal static string West => ControllerPromptAssets.Label(PadGlyph.West);
        internal static string North => ControllerPromptAssets.Label(PadGlyph.North);
        internal static string Bag => PlayStation ? ControllerPromptAssets.Label(PadGlyph.Touchpad)+" / "+ControllerPromptAssets.Label(PadGlyph.Select) : ControllerPromptAssets.Label(PadGlyph.Select);
        internal static string Start => ControllerPromptAssets.Label(PadGlyph.Start);
        internal static string Reload => ControllerPromptAssets.Label(PadGlyph.RightShoulder);
        internal static string Aid => ControllerPromptAssets.Label(PadGlyph.LeftShoulder);
        internal static string Trigger => ControllerPromptAssets.Label(PadGlyph.RightTrigger);
        internal static string EquipWeapon => ControllerPromptAssets.Label(PadGlyph.LeftTrigger);
        internal static Vector3 MousePosition => Active ? new Vector3(cursor.x,cursor.y,0) : Input.mousePosition;
        internal static bool MouseDown(int button) => Active ? button==0?primary:button==1&&secondary : Input.GetMouseButtonDown(button);
        internal static bool MouseHeld(int button) => Active ? button==0&&held : Input.GetMouseButton(button);
        private static Vector2 RawMouse => (Vector2)Input.mousePosition;
        private static Vector2 Stick(Vector2 v) {
            float m=v.magnitude; return m<=Deadzone?Vector2.zero:v.normalized*Mathf.Clamp01((m-Deadzone)/(1-Deadzone));
        }
        private static int Direction(Vector2 v) {
            if(v.sqrMagnitude<.16f) return -1;
            return Mathf.Abs(v.y)>=Mathf.Abs(v.x)?(v.y>0?0:2):(v.x>0?1:3);
        }
        private static bool NewStickActivity(Vector2 v,Vector2 previous) => v.sqrMagnitude>.01f && (previous.sqrMagnitude<=.01f || (v-previous).sqrMagnitude>.0625f);
        private static bool IsPrecision(PadContext c) => c==PadContext.Combat;
        private static bool IsPuzzle(PadContext c) => c==PadContext.Puzzle||c==PadContext.Paper;
        private static readonly List<Vector2> puzzlePoints = new List<Vector2>();
        private static readonly List<Vector2> puzzleDrawPoints = new List<Vector2>();
        private static bool puzzleTargetScope;
        private static bool puzzleDragging;
        private static int puzzleWidth, puzzleHeight;
        internal static int InteractionDirection => Active && context==PadContext.Interaction ? direction : -1;
        internal static bool InteractionConfirm => Active && context==PadContext.Interaction && primary && consumed!=Time.frameCount;
        internal static bool InteractionCancel => Active && context==PadContext.Interaction && secondary && consumed!=Time.frameCount;
        internal static void MoveToGUI(Vector2 local)
        {
            Vector2 point=ToCursorSpace(local);
            cursor=new Vector2(Mathf.Clamp(point.x,0,Mathf.Max(0,Screen.width-1)),Mathf.Clamp(point.y,0,Mathf.Max(0,Screen.height-1)));
        }
        internal static bool CollectingPuzzleTargets=>puzzleTargetScope;
        internal static void BeginPuzzleTargets(string view)
        {
            puzzleTargetScope=IsPuzzle(context)&&menuContext==view&&GUI.enabled&&Event.current.type==EventType.Repaint;
        }
        internal static void EndPuzzleTargets() { puzzleTargetScope=false; }
        internal static void RegisterPuzzleTarget(Rect rect)
        {
            if(!puzzleTargetScope||!GUI.enabled||rect.width<=0||rect.height<=0)return;
            Vector2 point=ToCursorSpace(rect.center);
            if(Visible(point)&&point.x>=0&&point.x<Screen.width&&point.y>=0&&point.y<Screen.height &&
                !puzzleDrawPoints.Exists(p=>(p-point).sqrMagnitude<1))puzzleDrawPoints.Add(point);
        }
        internal static void ClearPuzzleTargets(){puzzlePoints.Clear();puzzleDrawPoints.Clear();}
        
        internal static void Sample(PadContext next, string menu=null, bool dragging=false)
        {
            if(sampled==Time.frameCount)return;
            sampled=Time.frameCount;
            bool changed=context!=next||menuContext!=menu;
            if(changed){leftBlocked=previousLeft.sqrMagnitude>.001f;dpadBlocked=previousDpad.sqrMagnitude>.001f;previousDirection=-1;menuPoints.Clear();ClearPuzzleTargets();}
            context=next;menuContext=menu;
            if(puzzleDragging!=dragging || puzzleWidth!=Screen.width || puzzleHeight!=Screen.height)ClearPuzzleTargets();
            puzzleDragging=dragging;puzzleWidth=Screen.width;puzzleHeight=Screen.height;
            primary=secondary=held=released=inventory=equip=weaponTrigger=reload=aid=map=MenuPressed=BackPressed=false;
            direction=-1;ConfirmPressed=false;CursorMoved=false;
            bool mouseOrKey=Input.GetMouseButtonDown(0)||Input.GetMouseButtonDown(1)||Input.GetMouseButtonDown(2)||Mathf.Abs(Input.mouseScrollDelta.y)>.01f;
            bool menuMode=next==PadContext.Menu||next==PadContext.Confirmation;
            Vector2 physicalMouse=RawMouse;
            // Menus can switch back to the physical pointer on actual movement,
            // without requiring a click on a control. Ignore tiny device jitter.
            if(menuMode && physicalMouseKnown && (physicalMouse-previousPhysicalMouse).sqrMagnitude>=4f)
                mouseOrKey=true;
            previousPhysicalMouse=physicalMouse;
            physicalMouseKnown=Application.isFocused;
            Vector2 left=Vector2.zero,right=Vector2.zero,dpad=Vector2.zero;
            bool activity=false, p=false,b=false,h=false,up=false,inv=false,x=false,r=false,l=false,y=false,lt=false;
            Connected=false;
#if ENABLE_INPUT_SYSTEM
            // Do not let an idle second controller steal the active device.
            foreach(var candidate in Gamepad.all)
            {
                bool press=candidate.buttonSouth.wasPressedThisFrame||candidate.buttonEast.wasPressedThisFrame||candidate.buttonWest.wasPressedThisFrame||candidate.buttonNorth.wasPressedThisFrame||candidate.startButton.wasPressedThisFrame||candidate.selectButton.wasPressedThisFrame||candidate.leftShoulder.wasPressedThisFrame||candidate.rightShoulder.wasPressedThisFrame||candidate.rightTrigger.wasPressedThisFrame||candidate.leftTrigger.wasPressedThisFrame||candidate.leftStickButton.wasPressedThisFrame||candidate.rightStickButton.wasPressedThisFrame;
                if(candidate is DualShockGamepad ds) press|=ds.touchpadButton.wasPressedThisFrame;
                if(press||Stick(candidate.rightStick.ReadUnprocessedValue()).sqrMagnitude>.01f||Stick(candidate.leftStick.ReadUnprocessedValue()).sqrMagnitude>.01f||candidate.dpad.ReadValue().sqrMagnitude>.01f){device=candidate;break;}
            }
            if(device==null||!device.added)device=Gamepad.current;
            if(device==null&&Gamepad.all.Count>0)device=Gamepad.all[0];
            if(device!=null&&device.added){
                Connected=true;ps=device is DualShockGamepad;
                left=Stick(device.leftStick.ReadUnprocessedValue());right=Stick(device.rightStick.ReadUnprocessedValue());dpad=device.dpad.ReadValue();
                bool trigger=next==PadContext.Combat;
                p=device.buttonSouth.wasPressedThisFrame||trigger&&device.rightTrigger.wasPressedThisFrame;
                h=device.buttonSouth.isPressed||trigger&&device.rightTrigger.isPressed;
                up=device.buttonSouth.wasReleasedThisFrame||trigger&&device.rightTrigger.wasReleasedThisFrame;
                b=device.buttonEast.wasPressedThisFrame;x=device.buttonWest.wasPressedThisFrame;y=device.buttonNorth.wasPressedThisFrame;
                inv=device.selectButton.wasPressedThisFrame;
                if(device is DualShockGamepad dual)inv|=dual.touchpadButton.wasPressedThisFrame;
                r=device.rightShoulder.wasPressedThisFrame;l=device.leftShoulder.wasPressedThisFrame;
                lt=device.leftTrigger.wasPressedThisFrame;
                MenuPressed=device.startButton.wasPressedThisFrame;
                activity=p||b||x||y||inv||r||l||MenuPressed||device.rightTrigger.wasPressedThisFrame||device.leftTrigger.wasPressedThisFrame||device.leftStickButton.wasPressedThisFrame||device.rightStickButton.wasPressedThisFrame||NewStickActivity(left,previousLeft)||NewStickActivity(right,previousRight)||NewStickActivity(dpad,previousDpad);
            }
            mouseOrKey|=Keyboard.current!=null&&Keyboard.current.anyKey.wasPressedThisFrame;
            // A real click/key takes precedence over a held or drifting stick.
#endif
            previousLeft=left;previousRight=right;previousDpad=dpad;
            if(!Application.isFocused){Active=false;lastPad=false;MenuPressed=false;positioned=false;RestoreSystemCursor();return;}
            if(mouseOrKey)lastPad=false;else if(activity)lastPad=true;
            if(!Connected)lastPad=false;
            bool wasActive=Active;
            Active=Connected&&(menuMode||Mode==0?lastPad:Mode==2);
            // Start is always available, even in a locked mouse/keyboard mode.
            if(Mode==2&&!menuMode&&Connected&&PCKeyBindings.RawDown(PCAction.Back))MenuPressed=true;
            if(!Active){cursor=RawMouse;positioned=true;leftBlocked=left.sqrMagnitude>.001f;dpadBlocked=dpad.sqrMagnitude>.001f;previousDirection=-1;return;}
            if(!positioned||!wasActive){cursor=RawMouse;positioned=true;}
            if(left.sqrMagnitude<.001f)leftBlocked=false;
            if(leftBlocked)left=Vector2.zero;
            if(dpad.sqrMagnitude<.001f)dpadBlocked=false;
            if(dpadBlocked)dpad=Vector2.zero;
            Vector2 motion=(IsPrecision(next)||IsPuzzle(next)&&dragging)&&left.sqrMagnitude>right.sqrMagnitude?left:right;
            CursorMoved=motion.sqrMagnitude>.0001f;
            if(next!=PadContext.Elevator)cursor+=motion*motion.magnitude*(Screen.height*.85f*Sensitivity*Mathf.Min(Time.unscaledDeltaTime,.05f));
            cursor.x=Mathf.Clamp(cursor.x,0,Mathf.Max(0,Screen.width-1));cursor.y=Mathf.Clamp(cursor.y,0,Mathf.Max(0,Screen.height-1));
            int dir=Direction(dpad.sqrMagnitude>.01f?dpad:IsPrecision(next)||IsPuzzle(next)&&dragging?Vector2.zero:left);
            if(dir!=previousDirection)direction=dir;
            previousDirection=dir;
            if(menuMode&&direction>=0){if(next==PadContext.Menu)Snap(direction);direction=-1;}
            bool puzzleDirection=IsPuzzle(next)&&direction>=0;
            if(puzzleDirection&&!dragging&&(!h||p))SnapPuzzle(direction);
            bool confirm=next==PadContext.Inventory||next==PadContext.Dialogue||next==PadContext.Confirmation||next==PadContext.Elevator;
            bool back=next==PadContext.Menu||next==PadContext.Inventory||next==PadContext.Map||next==PadContext.Dialogue||next==PadContext.Puzzle||next==PadContext.Paper||next==PadContext.Confirmation||next==PadContext.Elevator;
            weaponTrigger=lt&&(next==PadContext.Explore||next==PadContext.Combat);
            primary=p&&!confirm&&!b&&!inv&&!x&&!weaponTrigger&&!r&&!l&&!y&&!puzzleDirection&&(direction<0||next==PadContext.Interaction);secondary=b&&!back;held=h&&!confirm&&!b;released=up&&!confirm;
            BackPressed=b&&back;inventory=inv;equip=x;reload=r;aid=l;map=y;
            ConfirmPressed=p&&confirm;
        }
        private static bool ConfirmPressed;
        internal static void Merge(ref PCKeyboardInput keys)
        {
            if(!Active)return;
            keys.Direction=context==PadContext.Interaction||IsPuzzle(context)?-1:direction;keys.Inventory=inventory;keys.EquipOrUse=equip;keys.WeaponTrigger=weaponTrigger;keys.Reload=reload;keys.FirstAid=aid;keys.Map=map;
            keys.Confirm=ConfirmPressed;keys.Continue=false;keys.Escape=BackPressed;
        }
        internal static void ConsumePointer() {consumed=Time.frameCount;}
        private static bool VirtualEvent => Active&&Event.current!=null&&Event.current.type==EventType.Repaint&&sampled==Time.frameCount&&consumed!=Time.frameCount;
        internal static Vector2 Position {
            get {
                if(!Active)return Event.current.mousePosition;
                if (explicitViewport)
                    return (ScreenTopLeft(cursor) - viewportOrigin) / viewportScale - guiOffset;
                // Legacy conversion for sessions that have not registered a viewport.
                Vector2 delta=cursor-RawMouse;delta.y=-delta.y;
                return GUIUtility.ScreenToGUIPoint(GUIUtility.GUIToScreenPoint(Event.current.mousePosition)+delta);
            }
        }
        internal static EventType Type(Event e) {
            if(!VirtualEvent)return e.type;
            if(primary||secondary)return EventType.MouseDown;
            if(released)return EventType.MouseUp;
            if(held)return EventType.MouseDrag;
            return e.type;
        }
        internal static int ButtonIndex(Event e)=>VirtualEvent?(secondary?1:0):e.button;
        internal static void Use(Event e){if(Active&&e.type==EventType.Repaint)ConsumePointer();else e.Use();}
        private static Vector2 ToCursorSpace(Vector2 local)
        {
            if (explicitViewport)
                return ScreenTopLeft(viewportOrigin + (local + guiOffset) * viewportScale);
            Vector2 d=GUIUtility.GUIToScreenPoint(local)-GUIUtility.GUIToScreenPoint(Event.current.mousePosition);
            return RawMouse+new Vector2(d.x,-d.y);
        }
        // Directional selector focus uses each skin's actual hit rectangles, not
        // room navigation or a synthetic operating-system mouse event.
        // The virtual cursor remains on the highlighted action after release.
        internal static void FocusInteraction(Rect up, Rect right, Rect? down, Rect left)
        {
            if (context != PadContext.Interaction || !GUI.enabled || !VirtualEvent ||
                direction < 0 || interactionFocusFrame == Time.frameCount) return;
            interactionFocusFrame = Time.frameCount;
            Rect? destination = direction == 0 ? up : direction == 1 ? right : direction == 2 ? down : left;
            if (!destination.HasValue)
            {
                // Down has no action on a three-option layout. Do not activate
                // the previously selected icon on a simultaneous Down + A.
                if (primary) ConsumePointer();
                return;
            }
            MoveToGUI(destination.Value.center);
        }
        private static void SnapPuzzle(int dir)
        {
            Vector2 axis=dir==0?Vector2.up:dir==1?Vector2.right:dir==2?Vector2.down:Vector2.left;
            float best=float.MaxValue;
            Vector2 found=cursor;
            foreach(var point in puzzlePoints)
            {
                Vector2 delta=point-cursor;
                float forward=Vector2.Dot(delta,axis);
                if(forward<3)continue;
                float score=delta.magnitude+Mathf.Abs(delta.x*axis.y-delta.y*axis.x)*2;
                if(score<best){best=score;found=point;}
            }
            // No wrap when already on a control. If free aiming left the
            // cursor outside all controls, give the first direction a target.
            if(best==float.MaxValue && !puzzlePoints.Exists(point=>(point-cursor).sqrMagnitude<9))
                foreach(var point in puzzlePoints)
                {
                    float score=(point-cursor).sqrMagnitude;
                    if(score<best){best=score;found=point;}
                }
            if(found!=cursor){cursor=found;CursorMoved=true;}
        }
        private static void Snap(int dir){
            Vector2 axis=dir==0?Vector2.up:dir==1?Vector2.right:dir==2?Vector2.down:Vector2.left;
            float best=float.MaxValue;Vector2 found=cursor;bool any=false;
            foreach(Vector2 point in menuPoints){Vector2 d=point-cursor;float forward=Vector2.Dot(d,axis);if(forward<3)continue;float score=d.magnitude+Mathf.Abs(d.x*axis.y-d.y*axis.x)*2;if(score<best){best=score;found=point;any=true;}}
            if(!any&&menuPoints.Count>0){foreach(Vector2 point in menuPoints){float score=Vector2.Dot(point,axis);if(score<best){best=score;found=point;}}}
            cursor=found;
        }
        // IMGUI is not driven by synthetic OS mouse events. Route a single
        // controller edge during Repaint, keeping Layout and actual GUI events intact.
        internal static bool BeginGUI(){
            if(Active&&Event.current.isMouse)return false;
            clips.Clear();
            explicitViewport = false;
            guiOffsets.Clear();
            guiOffset = Vector2.zero;
            if(Event.current.type==EventType.Repaint){
                drawPoints.Clear();puzzleDrawPoints.Clear();puzzleTargetScope=false;
                nativePointerDrawn=false;systemCursorRequested=true;
            }
            return true;
        }
        internal static void EndGUI(){
            // The callers have restored GUI.matrix by this point. The fallback
            // cross is drawn in screen pixels, not in the preceding local viewport.
            bool useScreenCursor = explicitViewport;
            explicitViewport = false;
            guiOffsets.Clear();
            guiOffset = Vector2.zero;
            if(Event.current.type!=EventType.Repaint)return;
            menuPoints.Clear();menuPoints.AddRange(drawPoints);
            puzzlePoints.Clear();puzzlePoints.AddRange(puzzleDrawPoints);puzzleTargetScope=false;
            if(!Application.isFocused){SetSystemCursorVisible(true);return;}
            if(!Active){SetSystemCursorVisible(systemCursorRequested);return;}
            SetSystemCursorVisible(false);
            if(!systemCursorRequested||nativePointerDrawn||context==PadContext.Elevator)return;
            Matrix4x4 old=GUI.matrix;Color color=GUI.color;GUI.matrix=Matrix4x4.identity;GUI.color=Color.white;
            Vector2 pos=useScreenCursor ? ScreenTopLeft(cursor) : Position;float size=Mathf.Clamp(Screen.height/55f,12,24);
            GUI.Label(new Rect(pos.x-size*.5f,pos.y-size*.5f,size*2,size*2),"+",new GUIStyle(GUI.skin.label){fontSize=(int)size,fontStyle=FontStyle.Bold,normal={textColor=Color.white}});
            GUI.color=color;GUI.matrix=old;
        }
        // GUI renderers declare intent; only EndGUI applies it to OS visibility.
        internal static void RequestSystemCursor(bool visible)
        {
            if(Event.current!=null && Event.current.type==EventType.Repaint)
                systemCursorRequested=visible;
        }
        private static void SetSystemCursorVisible(bool visible)
        {
            if(Cursor.visible!=visible)Cursor.visible=visible;
        }
        internal static void RestoreSystemCursor()
        {
            physicalMouseKnown=false;
            systemCursorRequested=true;
            SetSystemCursorVisible(true);
        }
        internal static void NativePointerDrawn(){nativePointerDrawn=true;}
        private static bool Visible(Vector2 point){foreach(Rect clip in clips)if(!clip.Contains(point))return false;return true;}
        internal static Vector2 BeginScrollView(Rect r,Vector2 scroll,Rect content){
            Vector2 a=ToCursorSpace(r.min),b=ToCursorSpace(r.max);
            Rect clip=Rect.MinMaxRect(Mathf.Min(a.x,b.x),Mathf.Min(a.y,b.y),Mathf.Max(a.x,b.x),Mathf.Max(a.y,b.y));
            if(Active&&GUI.enabled&&VirtualEvent&&Visible(cursor)&&clip.Contains(cursor)){
                float max=Mathf.Max(0,content.height-r.height);
                if(aid||reload){scroll.y=Mathf.Clamp(scroll.y+(reload?1:-1)*r.height*.85f,0,max);ConsumePointer();}
                else if(held&&Position.x>=r.xMax-16&&max>0){scroll.y=max*Mathf.Clamp01((Position.y-r.y)/Mathf.Max(1,r.height));ConsumePointer();}
            }
            clips.Push(clip);
            Vector2 actual = GUI.BeginScrollView(r,scroll,content);
            // Match IMGUI's rounded content translation, including nonzero viewRect origins.
            PushGUIOffset(r.position + new Vector2(Mathf.Round(-actual.x-content.x), Mathf.Round(-actual.y-content.y)));
            return actual;
        }
        internal static void EndScrollView(){GUI.EndScrollView();PopGUIOffset();if(clips.Count>0)clips.Pop();}
        internal static bool Button(Rect rect,string text,GUIStyle style)=>Button(rect,new GUIContent(text),style);
        internal static bool Button(Rect rect,GUIContent content,GUIStyle style){
            bool clicked=GUI.Button(rect,content,style);
            if(!GUI.enabled||Event.current.type!=EventType.Repaint)return clicked;
            Vector2 center=ToCursorSpace(rect.center);
            if(context==PadContext.Menu&&Visible(center))drawPoints.Add(center);
            RegisterPuzzleTarget(rect);
            if(!Active)return clicked;
            if(VirtualEvent&&primary&&Visible(cursor)&&rect.Contains(Position)){ConsumePointer();return true;}
            return clicked;
        }
        internal static float Slider(Rect r,float value,float min,float max){
            float native=GUI.HorizontalSlider(r,value,min,max);
            if(GUI.enabled&&context==PadContext.Menu&&Event.current.type==EventType.Repaint)drawPoints.Add(ToCursorSpace(r.center));
            if(Active&&GUI.enabled&&VirtualEvent&&held&&Visible(cursor)&&r.Contains(Position)){ConsumePointer();return Mathf.Lerp(min,max,Mathf.Clamp01((Position.x-r.x)/Mathf.Max(1,r.width)));}
            return native;
        }
        internal static bool Toggle(Rect r,bool value,string label){
            bool result=GUI.Toggle(r,value,label);
            if(Active&&GUI.enabled&&VirtualEvent&&primary&&Visible(cursor)&&r.Contains(Position)){ConsumePointer();return !value;}
            return result;
        }
        internal static void Prompt(Rect r,PadGlyph button,string text,GUIStyle source)
        {
            if(Event.current.type!=EventType.Repaint)return;
            text=text??"";
            var style=new GUIStyle(source){alignment=TextAnchor.MiddleLeft,wordWrap=false,padding=new RectOffset()};
            float size=Mathf.Max(1,Mathf.Min(r.height-4,15)), iconWidth=ControllerPromptAssets.Width(button,size), gap=4;
            if(iconWidth>r.width*.40f)
            {
                size*=r.width*.40f/iconWidth;
                iconWidth=r.width*.40f;
            }
            if(style.fontSize<=0)style.fontSize=11;
            while(style.fontSize>6&&style.CalcSize(new GUIContent(text)).x>r.width-iconWidth-gap)style.fontSize--;
            float labelWidth=Mathf.Min(Mathf.Max(1,r.width-iconWidth-gap),style.CalcSize(new GUIContent(text)).x+1);
            // Center the entire icon/text pair, not a left-pinned icon and an
            // independently centered label. This also clears notebook binding.
            float x=r.center.x-(iconWidth+gap+labelWidth)/2;
            ControllerPromptAssets.Draw(new Rect(x,r.center.y-size/2,iconWidth,size),button);
            GUI.Label(new Rect(x+iconWidth+gap,r.y,labelWidth,r.height),text,style);
        }
        internal static string Describe(PCAction action){
            switch(action){case PCAction.Inventory:return Bag;case PCAction.EquipOrUse:return West;case PCAction.Reload:return Reload;case PCAction.FirstAid:return Aid;case PCAction.Map:return North;case PCAction.Continue:case PCAction.Confirm:return South;case PCAction.Back:return East;case PCAction.Up:case PCAction.Down:case PCAction.Left:case PCAction.Right:return "D-pad / left stick";default:return null;}
        }
    }
}
