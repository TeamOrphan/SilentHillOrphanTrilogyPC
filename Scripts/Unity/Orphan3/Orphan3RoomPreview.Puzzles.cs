using System;
using System.Linq;
using UnityEngine;
using SilentHillPort.Orphan3;

namespace SilentHillPort.Unity
{
    public sealed partial class Orphan3RoomPreview
    {
        private Vector2 puzzleOrigin, paperGrab;
        private float puzzleScale;
        private bool puzzleDeath;
        private int elevatorRow = -1;
        private float clockRepeatAt, clockRepeatDelay;
        private int clockHeldDirection;
        [SerializeField] private Vector2Int clockHourAnchor = new Vector2Int(115, 125);
        [SerializeField] private Vector2Int clockMinuteAnchor = new Vector2Int(115, 113);

        private void SetupPuzzleCanvas(float w, float h)
        {
            puzzleScale = Mathf.Min(w / 240f, (h - 25) / 320f);
            puzzleOrigin = new Vector2((w - 240 * puzzleScale) / 2, 0);
        }
        private Rect PuzzleRect(float x, float y, float w, float h) => new Rect(puzzleOrigin.x + x*puzzleScale, puzzleOrigin.y + y*puzzleScale, w*puzzleScale, h*puzzleScale);
        private Vector2 PuzzleMouse => (Event.current.mousePosition - puzzleOrigin) / puzzleScale;
        private void PuzzleSprite(int descriptor, int animation, int group, int x, int y)
        {
            if (Event.current.type != EventType.Repaint) return;
            DrawLayer(new Orphan3SceneLayer { Descriptor = descriptor, Animation = animation, X = x, Y = y, PreferredGroup = group, Label = "Puzzle" }, puzzleOrigin, puzzleScale);
        }
        private bool PuzzleFrame(int descriptor, int frame, int x, int y, int w, int h)
        {
            if (Event.current.type != EventType.Repaint) return true;
            return TryDrawFrame(new[] {descriptor,frame}, PuzzleRect(x,y,w,h));
        }
        private bool PuzzleClick(Rect bounds)
        {
            var ev = Event.current;
            if (ev.type != EventType.MouseDown || ev.button != 0 || !bounds.Contains(ev.mousePosition)) return false;
            ev.Use();
            return true;
        }
        private void ConfirmCorePuzzle()
        {
            int mode = runtime.State.PendingMode;
            var p = Play.Puzzle;
            if (mode == 2 && p.Selected >= 0) return;
            AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(mode) + ".submit");
            if (mode == 5 && !p.IsSolved)
            {
                p.Selected = -1;
                AudioUi("puzzle.sand.wrong", "puzzle.fail");
                p.Feedback = "The amount is incorrect.";
                return;
            }
            if (mode == 4 && !p.IsSolved || mode == 6 && !p.IsSolved)
            {
                Play.RejectPuzzleAttempt();
                puzzleDeath = runtime.State.Health <= 0;
                ClearSelection();
                PullSequence();
                return;
            }
            if (Play.CompletePuzzle()) { ClearSelection(); PullSequence(); }
            else
            {
                AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(mode) + ".fail", "puzzle.fail");
                p.Feedback = "Not solved yet, or requirements not met.";
            }
        }

        private void DrawCorePuzzle(float w, float h)
        {
            var p = Play.Puzzle;
            if (runtime.State.PendingMode == 7) { DrawElevator(w,h); return; }
            SetupPuzzleCanvas(w,h);
            Fill(new Rect(0,0,w,h),Color.black);
            switch (runtime.State.PendingMode)
            {
                case 2: DrawPaperPuzzle(p); break;
                case 3: DrawClockPuzzle(p); break;
                case 4: DrawCodePuzzle(p); break;
                case 5: DrawVesselPuzzle(p); break;
                case 6: DrawPearlPuzzle(p); break;
            }
            if (runtime.State.PendingMode == 0) return;
            if (!string.IsNullOrEmpty(p.Feedback)) GUI.Label(new Rect(4,h-43,w-8,18),p.Feedback,new GUIStyle(GUI.skin.label){fontSize=10});
            if (FlatButton(new Rect(4,h-23,62,22), "Back")) { Play.CancelPuzzle(); ClearSelection(); return; }
            if (p.Mode == 2 && FlatButton(new Rect(70,h-23,77,22),"Rotate (R)")) p.Rotate(p.Selected);
            if (p.Mode == 4 && p.Digits.All(d => d < 0) && FlatButton(new Rect(70,h-23,65,22),"Clue"))
                p.Feedback = runtime.Localization.Resolve(420);
            if (p.Mode != 5 && FlatButton(new Rect(w-84,h-23,80,22),"Confirm")) ConfirmCorePuzzle();
        }

        private void DrawPaperPuzzle(Orphan3PuzzleState p)
        {
            Vector2 mouse = PuzzleMouse;
            bool inside = mouse.x >= 0 && mouse.x < 240 && mouse.y >= 0 && mouse.y < 320;
            var ev = Event.current;
            if (inside && p.Selected >= 0 && (ev.type == EventType.MouseMove || ev.type == EventType.MouseDrag || ev.type == EventType.Repaint || ev.type == EventType.MouseDown))
                p.MovePaper(Mathf.RoundToInt(mouse.x-paperGrab.x),Mathf.RoundToInt(mouse.y-paperGrab.y));
            if (inside && ev.type == EventType.MouseDown)
            {
                if (ev.button == 1 && p.Selected >= 0) { p.Rotate(p.Selected); ev.Use(); }
                else if (ev.button == 0)
                {
                    if (p.Selected >= 0)
                    {
                        p.Selected = -1;
                        AudioUi("puzzle.paper.drop");
                        ev.Use();
                        if (p.IsSolved) { ConfirmCorePuzzle(); return; }
                    }
                    else
                    {
                        int hit = p.HitPaper((int)mouse.x,(int)mouse.y);
                        if (hit >= 0) { paperGrab = mouse - new Vector2(p.X[hit],p.Y[hit]); p.PickPaper(hit); }
                        ev.Use();
                    }
                }
            }
            foreach (int i in Enumerable.Range(0,3).OrderBy(i=>p.Layers[i]))
            {
                if (p.Selected == i) Fill(PuzzleRect(p.X[i]-2,p.Y[i]-2,p.Width(i)+4,p.Height(i)+4),new Color(.75f,.7f,.45f));
                if (!PuzzleFrame(i==2 ? 0x0100018a : 0x0100018b,p.Rotations[i],p.X[i],p.Y[i],p.Width(i),p.Height(i)))
                    GUI.Box(PuzzleRect(p.X[i],p.Y[i],p.Width(i),p.Height(i)),"Missing paper art");
            }
            var reminder = FixedInk(new GUIStyle(GUI.skin.label)
            {
                fontSize = 9, wordWrap = true, alignment = TextAnchor.UpperCenter,
                padding = new RectOffset(2, 2, 0, 0)
            }, Color.white);
            Rect reminderBounds = PuzzleRect(4, 2, 232, 42);
            string instructions = "Click to pick up/drop; R or right-click rotates.";
            reminderBounds.height = Mathf.Max(reminderBounds.height, reminder.CalcHeight(new GUIContent(instructions), reminderBounds.width));
            GUI.Label(reminderBounds, instructions, reminder);
            DrawPaperConnectionDebug(p);
        }

        private void DrawClockPuzzle(Orphan3PuzzleState p)
        {
            PuzzleSprite(0x0100018e,0x01000042,0,52,92);
            PuzzleSprite(0x0100018f, 0x0100006c, p.ClockHourGroup, clockHourAnchor.x, clockHourAnchor.y);
            PuzzleSprite(0x0100018f, 0x010000ab, p.ClockMinuteGroup, clockMinuteAnchor.x, clockMinuteAnchor.y);
            int y = 252;
            for (int i=0;i<2;i++)
            {
                int x = i==0 ? 52 : 154, direction = i==0 ? -1 : 1;
                var rect = PuzzleRect(x,y,34,17);
                if (!PuzzleFrame(0x0100018c,i,x,y,34,17)) GUI.Box(rect,i==0?"<":">");
                if (PuzzleClick(rect)) { p.AdjustClock(direction*5); clockHeldDirection=direction; clockRepeatDelay=.3f; clockRepeatAt=Time.unscaledTime+.3f; }
            }
            if (showLiveDiagnostics) GUI.Label(PuzzleRect(80,280,100,25),$"{(p.MinuteOfDay/60==0?12:p.MinuteOfDay/60)}:{p.MinuteOfDay%60:00}");
        }

        private void DrawCodePuzzle(Orphan3PuzzleState p)
        {
            PuzzleSprite(0x01000191,0x01000044,0,40,204);
            PuzzleSprite(0x01000192,0x01000045,0,0,0);
            PuzzleSprite(0x01000190,0x01000043,0,60,249);
            var ink = FixedInk(new GUIStyle(GUI.skin.label){fontSize=14,alignment=TextAnchor.MiddleLeft}, Color.white);
            GUI.Label(PuzzleRect(105,217,92,22),string.Join(" ",p.Digits.Select(d=>d<0?"_":d.ToString())),ink);
            // Native mobile input used the handset keypad; the PC retains keyboard
            // digits and supplies a small mouse keypad outside the original code line.
            for (int i=0;i<10;i++)
                if (FlatButton(PuzzleRect(4+(i%5)*47,4+(i/5)*30,44,27),i.ToString())) p.EnterDigit(i);
        }

        private void DrawVesselPuzzle(Orphan3PuzzleState p)
        {
            int[] x={26,131,180}, y={192,202,216}, w={45,39,32}, h={86,74,60};
            int[] anim={0x01000048,0x01000047,0x01000046};
            foreach(int i in new[]{2,1}) PuzzleSprite(0x01000194,anim[i],p.Vessels[i],x[i],y[i]);
            PuzzleSprite(0x01000194,0x0100004b,0,72,252);
            PuzzleSprite(0x01000194,anim[0],p.Vessels[0],x[0],y[0]);
            if (p.Selected>=0 && p.Selected<3) PuzzleSprite(0x01000194,0x0100004d+p.Selected,0,x[p.Selected],y[p.Selected]);
            for(int i=0;i<3;i++)
            {
                if (showLiveDiagnostics) GUI.Label(PuzzleRect(x[i],y[i]-25,w[i]+8,23),$"{p.Vessels[i]}/{Orphan3PuzzleState.Capacities[i]}");
                if (PuzzleClick(PuzzleRect(x[i],y[i],w[i],h[i])))
                {
                    if (p.Selected==i) { p.Selected=-1; AudioUi("puzzle.sand.deselect"); }
                    else if(p.Selected>=0) { p.Pour(p.Selected,i); p.Selected=-1; }
                    else { p.Selected=i; AudioUi("puzzle.sand.select"); }
                    p.Feedback="";
                }
            }
            if(PuzzleClick(PuzzleRect(72,252,53,28))) { AudioUi("puzzle.sand.switch"); ConfirmCorePuzzle(); }
            GUI.Label(PuzzleRect(4,8,232,40),"Select a vessel, then pour into another. Use the switch with four gallons selected.",new GUIStyle(GUI.skin.label){wordWrap=true,fontSize=10});
        }

        private void DrawPearlPuzzle(Orphan3PuzzleState p)
        {
            PuzzleSprite(0x01000197,0x01000054,0,0,0);
            PuzzleSprite(0x01000199,0x01000058,0,2,0);
            int[] x={47,120,186,120}, y={209,141,209,272};
            for(int i=0;i<4;i++)
            {
                int item=p.Sockets[i];
                if(item>=0)
                {
                    int anim=item==71?0x0100005a:item==68?0x0100005b:item==69?0x0100005c:0x01000059;
                    PuzzleSprite(0x0100019a,anim,0,x[i]+(item==71||item==69?3:1),y[i]+1);
                }
                else if (runtime.State.HasItem(p.SelectedPearl) && !p.Sockets.Contains(p.SelectedPearl) && (PuzzleMouse-new Vector2(x[i],y[i])).sqrMagnitude<196 && PuzzleClick(PuzzleRect(x[i]-14,y[i]-14,28,28)))
                { p.PlacePearl(i,p.SelectedPearl); p.SelectedPearl=-1; }
            }
            for(int i=0;i<4;i++)
            {
                int id=Orphan3PuzzleState.PearlOrder[i];
                Rect r=PuzzleRect(8+i*58,290,50,28);
                if(!runtime.State.HasItem(id)||p.Sockets.Contains(id)) continue;
                if(FlatButton(r,"")) { p.SelectedPearl=id; AudioUi("puzzle.pearl.select." + id, "puzzle.pearl.select"); }
                DrawBagIcon(id,r);
                if(p.SelectedPearl==id) Outline(r);
            }
        }
        private void DrawElevator(float w,float h)
        {
            if(elevatorRow<0) elevatorRow=3-runtime.State.Layout;
            Rect panel=new Rect(w*.125f,h/2-48,w*.75f,96);
            DrawTiledPanel(panel);
            for(int i=0;i<3;i++)
            {
                Rect row=new Rect(panel.x+8,panel.y+8+i*26,panel.width-16,26);
                if(elevatorRow==i) Fill(row,new Color32(187,187,187,255));
                GUI.Label(row,runtime.Localization.Resolve(492-i),PanelText(12,TextAnchor.MiddleCenter));
                if(PuzzleClick(row)) { Play.SelectFloor(3-i); elevatorRow=-1; ClearSelection(); return; }
            }
            if(FlatButton(new Rect(w/2-40,h-28,80,24),"Back")) { AudioUi("elevator.menu.cancel"); Play.CancelPuzzle(); elevatorRow=-1; ClearSelection(); }
        }
        private void DrawPuzzleDeath(float w,float h)
        {
            DrawTiledPanel(new Rect(8,h-94,w-16,86));
            GUI.Label(new Rect(DialogueTextInset,h-88,w-DialogueTextInset-14,42),runtime.Localization.Resolve(479),PanelText(12));
            if(runtime.Checkpoints.Exists && PanelButton(new Rect(DialogueTextInset,h-39,106,24),runtime.Localization.Resolve(478))) { puzzleDeath=false; RetryCombat(); }
            if(PanelButton(new Rect(w-120,h-39,106,24),runtime.Localization.Resolve(441))) { puzzleDeath=false; LeaveCombatToTitle(); }
        }
    }
}
