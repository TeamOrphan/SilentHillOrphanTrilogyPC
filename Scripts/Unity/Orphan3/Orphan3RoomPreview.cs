using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;
using SilentHillPort.Orphan3;
using SilentHillPort.Core;

namespace SilentHillPort.Unity
{
    /// <summary>Phase 2 exploration and diagnostics, independent of the legacy RoomPreview.</summary>
    public sealed partial class Orphan3RoomPreview : MonoBehaviour
    {
        private Orphan3GameRuntime runtime;
        private ScriptBootstrap cursorSettings;
        private Action returnToSelection;
        private readonly Dictionary<int, Texture2D> atlases = new Dictionary<int, Texture2D>();
        private readonly Dictionary<string, Texture2D> frames = new Dictionary<string, Texture2D>();
        private readonly HashSet<string> errors = new HashSet<string>();
        private readonly HashSet<Orphan3SceneLayer> hidden = new HashSet<Orphan3SceneLayer>();
        private bool title = true, eventView = true, showBounds, diagnostics;
        private bool phoneCrop;
        private int narrative = -1, groupIndex, sequenceId = 4;
        private int[][] sequence;
        private bool inventoryOpen, mapOpen;
        private int inventoryIndex, selectedItem = -1, targetId = -1, targetKind = -1;
        private Orphan3SceneLayer hovered;
        private bool selectorOpen, replayOnly;
        private Vector2 selectorOrigin;
        private Texture2D corridorSurface;
        private Orphan3SceneLayer[] composedCorridor;
        private bool useNativeCorridorSurface = true;
        private readonly List<int> phoneDigits = new List<int>();
        private float phoneResultUntil;
        private bool phoneCorrect;
        private Orphan3Exploration Play => runtime.Exploration;
        private bool HasMessage => Play.Messages.Count > 0;
        private bool Modal => puzzleDeath || narrative >= 0 || HasMessage || inventoryOpen || mapOpen || runtime.State.PendingMode != 0 || runtime.State.BattlePending >= 0;
        private List<Orphan3SceneLayer> CurrentLayers => runtime.State.EventActive ? runtime.Room.EventRoom : runtime.Room.Corridor;
        private Vector2 scroll;
        private float width = 360, height = 320;
        // Raw transform bypass is available only in the diagnostic viewer.
        private bool applyTransforms = true;
        private string status = "Exploration prototype / group-zero rendering. F8 toggles diagnostics.";

        public void Initialize(Orphan3GameRuntime game, Action back, Vector2 viewport, ScriptBootstrap settings = null)
        {
            runtime = game;
            cursorSettings = settings;
            InitializeSequelSelector();
            returnToSelection = back;
            // Existing serialized 0.1 components retain their old default.
            if (Mathf.Approximately(viewport.x, 360) && Mathf.Approximately(viewport.y, 270))
                viewport = new Vector2(360, 320);
            width = Mathf.Clamp(viewport.x, 180, 720);
            height = Mathf.Clamp(viewport.y, 160, 600);
            Cursor.visible = true;
            InitializeSessionAudio();
            Play.Combat.SoundCue = PlayCombatMidi;
        }

        private void NewGame()
        {
            sessionAudio?.Stop();
            ResetAudioObservation();
            title = false;
            messageScroll = Vector2.zero;
            pauseOpen = false;
            puzzleDeath = false;
            elevatorRow = -1;
            clockHeldDirection = 0;
            eventView = true;
            Play.Reset();
            AudioUi("ui.menu.new");
            StopCombatAudio();
            inventoryOpen = mapOpen = selectorOpen = false;
            selectedItem = targetId = targetKind = -1;
            inventoryIndex = 0;
            examineReturnItem = -1;
            mapFloor = 1;
            assetInspector = false;
            hovered = null;
            phoneDigits.Clear(); phoneResultUntil = 0;
            sequenceId = 4;
            replayOnly = false;
            sequence = runtime.OpeningNarrative;
            narrative = 0;
            ResetDiagnosticState();
            diagnostics = false;
            phoneCrop = false;
        }

        private void ContinueGame()
        {
            sessionAudio?.Stop();
            ResetAudioObservation();
            if (!Play.RestoreCheckpoint()) { status = "CONTINUE ERROR: " + Play.Status; return; }
            StopCombatAudio();
            AudioUi("ui.menu.continue");
            title = false;
            messageScroll = Vector2.zero;
            pauseOpen = false;
            puzzleDeath = false;
            elevatorRow = -1;
            clockHeldDirection = 0;
            narrative = -1;
            replayOnly = false;
            inventoryOpen = mapOpen = selectorOpen = false;
            selectedItem = targetId = targetKind = examineReturnItem = -1;
            inventoryIndex = 0;
            phoneDigits.Clear(); phoneResultUntil = 0;
            diagnostics = markerInspector = assetInspector = false;
            eventView = runtime.State.EventActive;
            ResetDiagnosticState();
            PullSequence();
        }

        private void ResetDiagnosticState()
        {
            groupIndex = 0;
            hidden.Clear();
            applyTransforms = true;
            showBounds = false;
            scroll = Vector2.zero;
        }

        private void ToggleDiagnostics()
        {
            diagnostics = !diagnostics;
            assetInspector = markerInspector = visualInspector = false;
            if (!diagnostics)
            {
                ResetDiagnosticState();
                eventView = runtime.State.EventActive;
            }
        }

        private void FinishNarrative()
        {
            if (narrative < 0) return;
            AudioUi("cutscene.end." + sequenceId, "cutscene.end");
            sessionAudio?.StopVoice();
            narrative = -1;
            if (replayOnly) { replayOnly = false; return; }
            Play.Dispatch(9, sequenceId);
            if (runtime.State.ReturnToTitle) { sessionAudio?.Stop(); ResetAudioObservation(); title = true; ClearSelection(); return; }
            PullSequence();
        }

        private void PullSequence()
        {
            if (narrative >= 0 || HasMessage) return;
            int next = Play.TakeSequence();
            if (next < 0) return;
            sequenceId = next;
            sequence = ((object[])runtime.Tables.Array("GameMidlet.a.[[[I")[next])
                .Select(row => ((object[])row).Cast<int>().ToArray()).ToArray();
            narrative = sequence.Length > 0 ? 0 : -1;
        }

        private void Advance()
        {
            sessionAudio?.StopVoice();
            AudioUi("dialogue.advance");
            messageScroll = Vector2.zero;
            if (narrative >= 0)
            {
                if (narrative + 1 >= sequence.Length) FinishNarrative();
                else narrative++;
            }
            else if (HasMessage) Play.Messages.Dequeue();
            if (!HasMessage && examineReturnItem >= 0)
            {
                var bag = Bag();
                int index = Array.IndexOf(bag, examineReturnItem);
                inventoryOpen = index >= 0 && runtime.State.PendingMode == 0 && narrative < 0 &&
                    runtime.State.Area == examineArea && runtime.State.Facing == examineFacing &&
                    runtime.State.Event == examineEvent && runtime.State.World == examineWorld &&
                    runtime.State.EventActive == examineEventActive;
                if (inventoryOpen) AudioUi("ui.inventory.return");
                if (inventoryOpen) inventoryIndex = inventoryIndex >= 0 && inventoryIndex < bag.Length && bag[inventoryIndex] == examineReturnItem ? inventoryIndex : index;
                examineReturnItem = -1;
            }
            if (!HasMessage) PullSequence();
        }

        private int[] Bag() => runtime.State.Inventory.Where(Orphan3MapLayout.ShowInBag).ToArray();

        private void ClearSelection()
        {
            selectorOpen = false;
            selectedItem = targetId = targetKind = -1;
            hovered = null;
        }

        private void Move(int direction)
        {
            if (Modal) return;
            ClearSelection();
            Play.Navigate(direction);
            PullSequence();
        }

        private void Choose(Orphan3SceneLayer layer, int action)
        {
            if (layer == null || Modal) return;
            selectorOpen = false;
            AudioUi("ui.interaction.select." + (action == 1 ? "E" : action == 2 ? "H" : "I"), "ui.select");
            if (action == 1) Play.Look(layer);
            else if (action == 2) Play.Interact(layer, selectedItem);
            else if (action == 4)
            {
                targetId = layer.ObjectId; targetKind = layer.Kind;
                inventoryOpen = true; inventoryIndex = 0;
                return;
            }
            selectedItem = targetId = targetKind = -1;
            PullSequence();
        }

        private void ExamineBagItem(int item)
        {
            if (!runtime.State.HasItem(item)) return;
            AudioUi("ui.inventory.examine");
            examineReturnItem = item;
            examineArea = runtime.State.Area;
            examineFacing = runtime.State.Facing;
            examineEvent = runtime.State.Event;
            examineWorld = runtime.State.World;
            examineEventActive = runtime.State.EventActive;
            inventoryOpen = false;
            Play.ExamineItem(item);
            PullSequence();
            if (!HasMessage && narrative < 0)
            {
                inventoryOpen = runtime.State.PendingMode == 0;
                examineReturnItem = -1;
            }
        }

        private void UseBagItem(int item)
        {
            inventoryOpen = false;
            var target = CurrentLayers.FirstOrDefault(x => x.ObjectId == targetId && x.Kind == targetKind);
            if (target != null)
            {
                Play.Interact(target, item);
                ClearSelection();
            }
            else
            {
                ClearSelection();
                var result = Play.UseStandalone(item);
                if (result == Orphan3Exploration.BagAction.Map) OpenMap();
                else if (result == Orphan3Exploration.BagAction.Target) { selectedItem = item; AudioUi("item.target.select"); }
            }
            PullSequence();
        }

        private void PhoneDigit(int digit)
        {
            if (phoneResultUntil > 0 || phoneDigits.Count >= Play.PhoneCode.Length) return;
            phoneDigits.Add(digit);
            AudioUi("puzzle.phone.key." + (digit == 10 ? "star" : digit == 11 ? "hash" : digit.ToString()), "puzzle.phone.key");
            if (phoneDigits.Count == Play.PhoneCode.Length)
            {
                phoneCorrect = phoneDigits.SequenceEqual(Play.PhoneCode);
                if (phoneCorrect) AudioUi("puzzle.phone.correct");
                phoneResultUntil = Time.unscaledTime + 1f;
            }
        }

        private void Update()
        {
            if (runtime == null) return;
            var keys = PCKeyboardInput.Read();
            if (keys.Fullscreen) { Screen.fullScreen = !Screen.fullScreen; return; }
            if (selectorOptionsOpen)
            {
                if (keys.Escape) BackSelectorOptions();
                return;
            }
            if (keys.Debug && !title) { if (!diagnostics) eventView = runtime.State.EventActive; ToggleDiagnostics(); return; }
            if (title)
            {
                if (keys.Confirm || keys.Continue) NewGame();
                else if (keys.Escape) returnToSelection?.Invoke();
                return;
            }
            if (diagnostics)
            {
                if (keys.Escape) ToggleDiagnostics();
                return;
            }
            if (pauseOpen)
            {
                if (keys.Escape) pauseOpen = false;
                return;
            }
            if (keys.AtmosphereCycle != 0 && !inventoryOpen && !mapOpen && !puzzleDeath && !HasMessage && narrative < 0 && runtime.State.PendingMode == 0)
                presetNotice.Cycle(runtime.DataRoot, 2, WorldPresentationState.FromOrphan3(runtime.State.World) == WorldPresentationState.Otherworld, keys.AtmosphereCycle);
            if (narrative >= 0 || HasMessage)
            {
                if (keys.PageDelta != 0) messageScroll.y = Mathf.Max(0, messageScroll.y + keys.PageDelta * 54);
                else if (keys.Home) messageScroll.y = 0;
                else if (keys.End) messageScroll.y = messageScrollMax;
                else if (keys.Escape && narrative >= 0) { AudioUi("dialogue.skip"); FinishNarrative(); }
                else if (keys.Confirm || keys.Continue || keys.Escape) Advance();
                return;
            }
            if (puzzleDeath)
            {
                if (keys.Confirm || keys.Continue) { puzzleDeath=false; RetryCombat(); }
                else if (keys.Escape) { puzzleDeath=false; LeaveCombatToTitle(); }
                return;
            }
            if (runtime.State.PendingMode == 1)
            {
                if (phoneResultUntil > 0 && Time.unscaledTime >= phoneResultUntil)
                {
                    if (phoneCorrect) Play.SolvePhone(phoneDigits.ToArray());
                    else AudioUi("puzzle.phone.incorrect", "puzzle.fail");
                    phoneDigits.Clear(); phoneResultUntil = 0;
                    PullSequence();
                    return;
                }
                if (keys.Escape && phoneResultUntil == 0)
                { Play.CancelPuzzle(); phoneDigits.Clear(); }
                else if (Input.GetKeyDown(KeyCode.KeypadMultiply)) PhoneDigit(10);
                else for (int i = 0; i < 10; i++)
                    if (Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0 + i)) || Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0 + i))) { PhoneDigit(i); break; }
                return;
            }
            if (runtime.State.PendingMode >= 2)
            {
                int mode=runtime.State.PendingMode;
                if (keys.Escape) { Play.CancelPuzzle(); ClearSelection(); elevatorRow=-1; clockHeldDirection=0; return; }
                if (mode==7)
                {
                    if(elevatorRow<0) elevatorRow=3-runtime.State.Layout;
                    if(keys.Direction>=0) elevatorRow=(elevatorRow+(keys.Direction==0||keys.Direction==3?2:1))%3;
                    if(keys.Confirm||keys.Continue) { Play.SelectFloor(3-elevatorRow); elevatorRow=-1; ClearSelection(); }
                    return;
                }
                if(mode==2 && Input.GetKeyDown(KeyCode.R)) Play.Puzzle.Rotate(Play.Puzzle.Selected);
                else if(mode==3)
                {
                    if(keys.Direction==1||keys.Direction==3) Play.Puzzle.AdjustClock(keys.Direction==1?5:-5);
                    if(!Input.GetMouseButton(0)) clockHeldDirection=0;
                    if(clockHeldDirection!=0 && Time.unscaledTime>=clockRepeatAt)
                    {
                        Play.Puzzle.AdjustClock(clockHeldDirection*5);
                        clockRepeatDelay=Mathf.Max(.05f,clockRepeatDelay-.05f);
                        clockRepeatAt=Time.unscaledTime+clockRepeatDelay;
                    }
                }
                else if(mode==4)
                    for(int i=0;i<10;i++) if(Input.GetKeyDown((KeyCode)((int)KeyCode.Alpha0+i))||Input.GetKeyDown((KeyCode)((int)KeyCode.Keypad0+i))) { Play.Puzzle.EnterDigit(i); break; }
                if(keys.Confirm||keys.Continue) ConfirmCorePuzzle();
                return;
            }
            if (runtime.State.BattlePending >= 0)
            {
                UpdateCombat(keys);
                return;
            }
            if (mapOpen)
            {
                if (keys.Map || keys.Escape) mapOpen = false;
                else if (keys.Direction >= 0) mapFloor = Orphan3MapLayout.WrapFloor(mapFloor, keys.Direction == 0 || keys.Direction == 1 ? 1 : -1);
                return;
            }
            if (inventoryOpen)
            {
                var bag = Bag();
                if (keys.Inventory || keys.Escape) { inventoryOpen = false; ClearSelection(); }
                else if (bag.Length > 0)
                {
                    inventoryIndex = Mathf.Clamp(inventoryIndex, 0, bag.Length - 1);
                    if (keys.PageDelta != 0) inventoryIndex = Mathf.Clamp(inventoryIndex + keys.PageDelta * 16, 0, bag.Length - 1);
                    else if (keys.Direction >= 0)
                        inventoryIndex = Mathf.Clamp(inventoryIndex + (keys.Direction == 0 ? -4 : keys.Direction == 2 ? 4 : keys.Direction == 1 ? 1 : -1), 0, bag.Length - 1);
                    else if (keys.EquipOrUse) UseBagItem(bag[inventoryIndex]);
                    else if (keys.Confirm || keys.Continue) ExamineBagItem(bag[inventoryIndex]);
                }
                return;
            }
            if (Input.GetKeyDown(KeyCode.F5)) { Play.SaveCheckpoint(); return; }
            if (keys.Escape)
            {
                if (selectorOpen || selectedItem >= 0) ClearSelection();
                else pauseOpen = true;
            }
            else if (keys.Reload)
            {
                if (!selectorOpen) Play.ReloadEquipped();
            }
            else if (keys.FirstAid) UseExplorationAid();
            else if (keys.Inventory) { inventoryOpen = true; inventoryIndex = 0; }
            else if (keys.Map && runtime.State.HasItem(121)) OpenMap();
            else if (keys.Direction >= 0) Move(keys.Direction);
            else if (keys.Interaction != 0 && keys.Interaction != 3)
                Choose(selectorOpen ? CurrentLayers.FirstOrDefault(x => x.ObjectId == targetId && x.Kind == targetKind) : hovered, keys.Interaction);
            else if (keys.EquipOrUse && selectedItem >= 0) Choose(hovered, 2);
        }

        private Texture2D Atlas(int id)
        {
            if (atlases.TryGetValue(id, out Texture2D cached)) return cached;
            var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            try
            {
                if (!texture.LoadImage(runtime.Resources.Read(id, "png"), false)) throw new InvalidDataException("PNG decode failed.");
                texture.filterMode = FilterMode.Point;
                texture.wrapMode = TextureWrapMode.Clamp;
                atlases.Add(id, texture);
                return texture;
            }
            catch { Destroy(texture); throw; }
        }

        private Texture2D Frame(int descriptor, Orphan3Sprite sprite, Orphan3DrawPart part)
        {
            string key = descriptor.ToString("x8") + ":" + part.Frame + ":" + part.Transform;
            if (frames.TryGetValue(key, out Texture2D cached)) return cached;
            Texture2D atlas = Atlas(sprite.PngId);
            Orphan3Compositor.ValidateCrop(part, atlas.width, atlas.height);
            int w = part.SourceWidth, h = part.SourceHeight;
            if (w == 0 || h == 0) return null;
            int dw = part.Width, dh = part.Height;
            Color32[] source = atlas.GetPixels32();
            var output = new Color32[dw * dh];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    Orphan3Compositor.TransformPixel(part.Transform, w, h, x, y, out int dx, out int dy);
                    output[(dh - 1 - dy) * dw + dx] = source[(atlas.height - 1 - part.SourceY - y) * atlas.width + part.SourceX + x];
                }
            var result = new Texture2D(dw, dh, TextureFormat.RGBA32, false);
            result.SetPixels32(output);
            result.Apply(false, descriptor != 0x010001b7 && descriptor != 0x0100019c);
            result.filterMode = FilterMode.Point;
            result.wrapMode = TextureWrapMode.Clamp;
            frames.Add(key, result);
            return result;
        }

        private readonly WorldAtmosphereRenderer worldAtmosphere = new WorldAtmosphereRenderer();
        private readonly AtmospherePresetNotice presetNotice = new AtmospherePresetNotice();

        private void DrawLayer(Orphan3SceneLayer layer, Vector2 sceneOrigin, float artScale)
        {
            if ((diagnostics && hidden.Contains(layer)) || layer.Descriptor < 0 || layer.Animation < 0) return;
            try
            {
                var sprite = runtime.Visuals.Sprite(layer.Descriptor);
                var animation = runtime.Visuals.Animation(layer.Animation);
                if (animation.Groups.Length == 0) return;
                int group = diagnostics ? Mathf.Clamp(groupIndex, 0, animation.Groups.Length - 1) : layer.RenderGroup(animation.Groups.Length);
                var commands = Orphan3Compositor.Compose(layer, sprite, animation, group, !diagnostics || applyTransforms);
                foreach (var part in commands)
                {
                    Texture2D frame = Frame(layer.Descriptor, sprite, part);
                    if (frame != null)
                        worldAtmosphere.Draw(new Rect(sceneOrigin.x + part.X * artScale, sceneOrigin.y + part.Y * artScale, part.Width * artScale, part.Height * artScale), frame);
                }
            }
            catch (Exception ex)
            {
                string message = layer.Label + " " + layer.Descriptor.ToString("x8") + "/" + layer.Animation.ToString("x8") + ": " + ex.Message;
                if (errors.Add(message))
                {
                    Debug.LogWarning("SH3 " + message);
                    try { File.AppendAllText(Path.Combine(runtime.LogDirectory, "render_errors.txt"), message + Environment.NewLine); }
                    catch (IOException) { }
                    catch (UnauthorizedAccessException) { }
                }
                status = message;
            }
        }

        // Composite at native resolution before applying any fractional GUI scale.
        // Keep the old per-layer diagnostic path for direct comparisons.
        private Texture2D NativeCorridor(List<Orphan3SceneLayer> layers)
        {
            if (corridorSurface != null && composedCorridor != null && composedCorridor.SequenceEqual(layers))
                return corridorSurface;
            int w = Orphan3Compositor.ReferenceWidth;
            int h = Orphan3Compositor.ReferenceHeight;
            var pixels = new Color32[w * h];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = new Color32(0, 0, 0, 255);
            var sources = new Dictionary<int, Color32[]>();
            foreach (var layer in layers)
            {
                if (layer.Descriptor < 0 || layer.Animation < 0) continue;
                var sprite = runtime.Visuals.Sprite(layer.Descriptor);
                var animation = runtime.Visuals.Animation(layer.Animation);
                if (animation.Groups.Length == 0) continue;
                Texture2D atlas = Atlas(sprite.PngId);
                if (!sources.TryGetValue(sprite.PngId, out Color32[] source))
                {
                    source = atlas.GetPixels32();
                    sources.Add(sprite.PngId, source);
                }
                foreach (var part in Orphan3Compositor.Compose(layer, sprite, animation, layer.RenderGroup(animation.Groups.Length), true))
                {
                    Orphan3Compositor.ValidateCrop(part, atlas.width, atlas.height);
                    for (int y = 0; y < part.SourceHeight; y++)
                    for (int x = 0; x < part.SourceWidth; x++)
                    {
                        Orphan3Compositor.TransformPixel(part.Transform, part.SourceWidth, part.SourceHeight,
                            x, y, out int dx, out int dy);
                        dx += part.X;
                        dy += part.Y;
                        if (dx < 0 || dx >= w || dy < 0 || dy >= h) continue;
                        Color32 src = source[(atlas.height - 1 - part.SourceY - y) * atlas.width + part.SourceX + x];
                        if (src.a == 0) continue;
                        int index = (h - 1 - dy) * w + dx;
                        if (src.a == 255) pixels[index] = src;
                        else
                        {
                            Color32 dst = pixels[index];
                            pixels[index] = new Color32(
                                Orphan3Compositor.BlendChannel(src.r, dst.r, src.a),
                                Orphan3Compositor.BlendChannel(src.g, dst.g, src.a),
                                Orphan3Compositor.BlendChannel(src.b, dst.b, src.a), 255);
                        }
                    }
                }
            }
            if (corridorSurface == null)
            {
                corridorSurface = new Texture2D(w, h, TextureFormat.RGBA32, false);
                corridorSurface.filterMode = FilterMode.Point;
                corridorSurface.wrapMode = TextureWrapMode.Clamp;
            }
            corridorSurface.SetPixels32(pixels);
            corridorSurface.Apply(false, false);
            composedCorridor = layers.ToArray();
            return corridorSurface;
        }

        private bool DrawNativeCorridor(List<Orphan3SceneLayer> layers, Vector2 origin, float scale)
        {
            try
            {
                var surface = NativeCorridor(layers);
                worldAtmosphere.Draw(new Rect(origin.x, origin.y, surface.width * scale, surface.height * scale), surface);
                return true;
            }
            catch (Exception ex)
            {
                // Retain the original diagnostic renderer on an invalid resource.
                string message = "Native corridor surface: " + ex.Message;
                if (errors.Add(message)) Debug.LogWarning("SH3 " + message);
                return false;
            }
        }

        private static void Fill(Rect rectangle, Color color)
        {
            Color old = GUI.color;
            GUI.color = color;
            GUI.DrawTexture(rectangle, Texture2D.whiteTexture);
            GUI.color = old;
        }

        private static void Outline(Rect rect)
        {
            var color = new Color(1f, .7f, .25f, .9f);
            Fill(new Rect(rect.x, rect.y, rect.width, 1), color);
            Fill(new Rect(rect.x, rect.yMax - 1, rect.width, 1), color);
            Fill(new Rect(rect.x, rect.y, 1, rect.height), color);
            Fill(new Rect(rect.xMax - 1, rect.y, 1, rect.height), color);
        }

        private void OnGUI()
        {
            if (runtime == null) return;
            if (Event.current.isKey && !(selectorOptionsOpen && (optionsPage == 4 || optionsPage == 5))) Event.current.Use();
            Matrix4x4 previous = GUI.matrix;
            // Normal PC presentation reserves the same 256x256 room square as SH1/2.
            // Diagnostics retain native-pixel viewports for comparison with original art.
            float viewWidth = diagnostics ? (phoneCrop ? 240 : width) : Orphan3Compositor.PcRoomSize;
            float viewHeight = diagnostics ? (phoneCrop ? 320 : height) : Orphan3Compositor.PcRoomSize;
            float panelWidth = title || selectorOptionsOpen ? 420 : diagnostics ? viewWidth + 280 : PlayPanelWidth;
            float panelHeight = selectorOptionsOpen ? 480 : title ? 320 : diagnostics ? Mathf.Max(viewHeight + 100, visualInspector ? 490 : 468) : PlayPanelHeight;
            float scale = Mathf.Min(Screen.width / panelWidth, Screen.height / panelHeight);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - panelWidth * scale) / 2, (Screen.height - panelHeight * scale) / 2, 0), Quaternion.identity, new Vector3(scale, scale, 1));
            try
            {
                if (selectorOptionsOpen)
                {
                    if (Event.current.type == EventType.Repaint) Cursor.visible = true;
                    DrawSelectorOptions(panelWidth, panelHeight);
                    return;
                }
                if (title)
                {
                    if (Event.current.type == EventType.Repaint) Cursor.visible = true;
                    float titleScale = Screen.height / 320f;
                    GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(titleScale, titleScale, 1));
                    DrawPolishedTitle(Screen.width / titleScale, 320f);
                    return;
                }
                Fill(new Rect(0, 0, panelWidth, panelHeight), Color.black);
                // Zero at full reference size. Smaller viewports center-crop the
                // reference art for comparison only; native camera motion is deferred.
                float artScale = diagnostics ? 1f : Orphan3Compositor.FitScale(viewWidth, viewHeight);
                Vector2 origin = new Vector2((viewWidth - Orphan3Compositor.ReferenceWidth * artScale) / 2,
                    (viewHeight - Orphan3Compositor.ReferenceHeight * artScale) / 2);
                if (diagnostics) origin = new Vector2(Mathf.Floor(origin.x), Mathf.Floor(origin.y));
                float roomX = diagnostics ? 8 : PlayRoomX;
                float roomY = diagnostics ? 24 : PlayRoomY;
                GUI.BeginGroup(new Rect(roomX, roomY, viewWidth, viewHeight));
                try
                {
                    Fill(new Rect(0, 0, viewWidth, viewHeight), Color.black);
                    bool ordinaryBattle = !diagnostics && Play.Combat.Active && Play.Combat.Category != 4;
                    var layers = diagnostics ? (eventView ? runtime.Room.EventRoom : runtime.Room.Corridor) :
                        ordinaryBattle ? runtime.Room.Corridor : CurrentLayers;
                    if (Event.current.type == EventType.Repaint)
                    {
                        bool native = !diagnostics && (!runtime.State.EventActive || ordinaryBattle) && useNativeCorridorSurface;
                        bool available = !diagnostics && !pauseOpen && !inventoryOpen && !mapOpen && narrative < 0 && !puzzleDeath && runtime.State.PendingMode == 0;
                        worldAtmosphere.Begin(runtime.DataRoot, 2, WorldPresentationState.FromOrphan3(runtime.State.World) == WorldPresentationState.Otherworld, Play.Combat.Active && !Play.Combat.Dead, available);
                        try
                        {
                            if (!native || !DrawNativeCorridor(layers, origin, artScale))
                                foreach (var layer in layers) DrawLayer(layer, origin, artScale);
                            if (!diagnostics && Play.Combat.Active) DrawCombatScene(origin, artScale);
                        }
                        finally { worldAtmosphere.End(new Rect(0, 0, viewWidth, viewHeight)); }
                        if (!diagnostics && Play.Combat.Active) DrawCombatIndicators(origin, artScale);
                        if (diagnostics && showBounds)
                            foreach (var layer in layers)
                            {
                                int[] b = layer.HitBounds;
                                if (hidden.Contains(layer) || b == null || b.Length != 4 || b[0] < 0 || b[1] < b[0] || b[2] < 0 || b[3] < b[2]) continue;
                                Outline(new Rect(origin.x + b[0] * artScale, origin.y + b[2] * artScale, (b[1] - b[0] + 1) * artScale, (b[3] - b[2] + 1) * artScale));
                                GUI.Label(new Rect(origin.x + b[0], origin.y + b[2], 100, 22), layer.ObjectId.ToString());
                            }
                    }
                    if (!diagnostics && !pauseOpen)
                    {
                        if (!Modal) HandlePointer(layers, origin, artScale, viewWidth, viewHeight);
                        if (narrative >= 0) DrawNarrative(viewWidth, viewHeight);
                        else if (HasMessage) DrawMessage(viewWidth, viewHeight);
                        else if (puzzleDeath) DrawPuzzleDeath(viewWidth, viewHeight);
                        else if (runtime.State.PendingMode == 1) DrawPhone(viewWidth, viewHeight);
                        else if (runtime.State.PendingMode >= 2) DrawCorePuzzle(viewWidth, viewHeight);
                        else if (runtime.State.BattlePending >= 0) DrawCombatInterface(viewWidth, viewHeight);
                        else if (inventoryOpen) DrawInventory(viewWidth, viewHeight);
                        else if (mapOpen) DrawMap(viewWidth, viewHeight);
                        if (!inventoryOpen && !mapOpen && !HasMessage && narrative < 0 && runtime.State.PendingMode == 0)
                            presetNotice.Draw(viewWidth);
                    }
                }
                finally { GUI.EndGroup(); }
                var state = runtime.State;
                if (diagnostics)
                {
                    GUI.Label(new Rect(8, viewHeight + 25, viewWidth, 22), $"Area {state.Area} / facing {state.Facing} / event {state.Event} / HP {state.Health}");
                    GUI.Label(new Rect(8, viewHeight + 47, viewWidth, 45), (eventView || string.IsNullOrEmpty(runtime.Room.CorridorError) ? status : runtime.Room.CorridorError), new GUIStyle(GUI.skin.label) { wordWrap = true });
                    DrawInspector(viewWidth + 18, panelHeight);
                }
                else
                {
                    if (!pauseOpen && narrative < 0) DrawSideControls(viewWidth, viewHeight, roomX);
                    if (showLiveDiagnostics) DrawLiveDiagnostics(roomX, roomY, viewWidth);
                    if (pauseOpen) DrawPausePanel();
                }
                // Draw last, outside the clipped room group and over all bag controls.
                DrawSessionCursor(new Rect(roomX + origin.x, roomY + origin.y,
                    Orphan3Compositor.ReferenceWidth * artScale,
                    Orphan3Compositor.ReferenceHeight * artScale));
                DrawPointerPositionDebug(roomX, roomY, viewWidth, viewHeight, origin, artScale, panelWidth, panelHeight);
            }
            finally { GUI.matrix = previous; }
        }

        private void HandlePointer(List<Orphan3SceneLayer> layers, Vector2 origin, float scale, float w, float h)
        {
            Vector2 mouse = Event.current.mousePosition;
            bool inside = new Rect(origin.x, origin.y, Orphan3Compositor.ReferenceWidth*scale, Orphan3Compositor.ReferenceHeight*scale).Contains(mouse);
            hovered = inside ? Orphan3RoomRuntime.Hit(layers, Mathf.FloorToInt((mouse.x-origin.x)/scale), Mathf.FloorToInt((mouse.y-origin.y)/scale)) : null;
            Event ev = Event.current;
            if (selectorOpen && ev.type == EventType.MouseDown && ev.button == 1)
            {
                ClearSelection();
                ev.Use();
                return;
            }
            if (ev.type == EventType.MouseDown && inside && !selectorOpen)
            {
                if (ev.button == 1)
                {
                    ClearSelection();
                    ev.Use();
                }
                else if (ev.button == 0 && hovered != null)
                {
                    // Stairs are direct navigation, not an item or selector action.
                    if (Orphan3Exploration.IsStairHotspot(hovered))
                    {
                        var stair = hovered;
                        ClearSelection();
                        Play.Interact(stair);
                        PullSequence();
                    }
                    else if (selectedItem >= 0) Choose(hovered, 2);
                    else
                    {
                        targetId = hovered.ObjectId;
                        targetKind = hovered.Kind;
                        selectorOrigin = mouse;
                        selectorOpen = true;
                    }
                    ev.Use();
                }
            }
            if (selectorOpen)
            {
                var target = layers.FirstOrDefault(x => x.ObjectId == targetId && x.Kind == targetKind);
                if (target == null) { selectorOpen = false; return; }
                var sheet = SelectorComposite();
                SelectorLayout(sheet, w, h, out Rect art, out Rect eye, out Rect item, out Rect hand);
                if (!art.Contains(mouse) && Vector2.Distance(mouse, selectorOrigin) > 92f)
                {
                    ClearSelection();
                    return;
                }
                if (ev.type == EventType.MouseDown && ev.button == 0 && inside &&
                    !eye.Contains(mouse) && !hand.Contains(mouse) && !item.Contains(mouse))
                {
                    ClearSelection();
                    ev.Use();
                    return;
                }
                bool native = sheet != null;
                if (native) DrawNativeSelector(sheet, art, eye, item, hand);
                // Use the selected object, not the hotspot beneath the moving
                // mouse, so the title remains stable for the entire selector.
                float titleWidth = Mathf.Min(160f, w - 8f);
                float titleX = Mathf.Clamp(art.center.x - titleWidth / 2f, 4f, w - 4f - titleWidth);
                var titleBounds = new Rect(titleX, art.yMin - 32f, titleWidth, 30f);
                InteractionNameLabel.Draw(titleBounds, Play.HotspotName(target));
                if (native ? PuzzleClick(eye) : FlatButton(eye,"Eye")) Choose(target,1);
                else if (native ? PuzzleClick(hand) : FlatButton(hand,"Hand")) Choose(target,2);
                else if (native ? PuzzleClick(item) : FlatButton(item,"Item")) Choose(target,4);
            }
            else if (hovered != null)
            {
                string label = Play.HotspotName(hovered);
                GUI.Label(new Rect(6, 4, w-12, 20), label + (selectedItem >= 0 ? " / " + Play.Name(selectedItem) : ""), NoHoverText(GUI.skin.label));
            }
        }

        private void DrawMessage(float w, float h)
        {
            float y = h - 100;
            DrawTiledPanel(new Rect(8,y,w-16,94));
            DrawMessageText(new Rect(8 + DialogueTextInset, y + 8, w - DialogueTextInset - 28, 54), Play.Messages.Peek());
            if (PanelButton(new Rect(w-104,y+68,90,22), "Continue")) Advance();
        }

        private void DrawInventory(float w, float h)
        {
            DrawTiledPanel(new Rect(2,2,w-4,h-4));
            GUI.Label(new Rect(22,7,w-44,22), "Inventory", PanelText(13, TextAnchor.MiddleCenter));
            var bag = Bag();
            inventoryIndex = Mathf.Clamp(inventoryIndex, 0, Mathf.Max(0,bag.Length-1));
            int page = inventoryIndex / 16;
            for (int i = page*16; i < Mathf.Min(bag.Length,page*16+16); i++)
            {
                int j = i-page*16;
                var r = new Rect(22+(j%4)*55,32+(j/4)*37,51,35);
                Color old = GUI.color;
                
                bool icon = BagIconAvailable(bag[i]);
                if (FlatButton(r, icon ? new GUIContent("", Play.BagName(bag[i])) : new GUIContent(Play.BagName(bag[i])), new GUIStyle(GUI.skin.button){fontSize=9,wordWrap=true})) inventoryIndex = i;
                GUI.color = old;
                if (inventoryIndex == i && Event.current.type == EventType.Repaint) Outline(r);
                if (icon) DrawBagIcon(bag[i], new Rect(r.x+5,r.y+2,r.width-10,r.height-4));
                if (bag[i] == 72 || bag[i] == 73) GUI.Label(new Rect(r.x+32,r.y+15,24,14), runtime.State.ItemQuantity(bag[i]).ToString(),FixedInk(new GUIStyle(GUI.skin.label){fontSize=9},Color.black));
            }
            if (bag.Length > 0)
            {
                GUI.Label(new Rect(22,182,w-44,22), Play.BagName(bag[inventoryIndex]), PanelText(11, TextAnchor.MiddleCenter));
                string useLabel = targetId < 0 && (bag[inventoryIndex] == 118 || bag[inventoryIndex] == 111 || bag[inventoryIndex] == 120) ? runtime.Localization.Resolve(499) : runtime.Localization.Resolve(413);
                if (FlatButton(new Rect(22,206,68,23), useLabel)) UseBagItem(bag[inventoryIndex]);
                if (FlatButton(new Rect(94,206,76,23), runtime.Localization.Resolve(414))) ExamineBagItem(bag[inventoryIndex]);
            }
            if (FlatButton(new Rect(w-78,206,64,23), "X")) { inventoryOpen = false; ClearSelection(); }
            if (page > 0 && FlatButton(new Rect(22,231,50,18), "Prev")) inventoryIndex = (page-1)*16;
            if ((page+1)*16 < bag.Length && FlatButton(new Rect(76,231,50,18), "Next")) inventoryIndex = (page+1)*16;
        }

        private void DrawPhone(float w, float h)
        {
            SetupPuzzleCanvas(w,h);
            Fill(new Rect(0,0,w,h),Color.black);
            const int l=48,t=70;
            bool art=PuzzleFrame(0x01000189,0,l,t,144,179);
            PuzzleFrame(0x01000187,0,56,t-28,127,28);
            var ink = PhoneText();
            for(int i=0;i<6;i++)
            {
                int d=i<phoneDigits.Count?phoneDigits[i]:-1;
                GUI.Label(PuzzleRect(70+i*18,t-22,18,19),d<0?"_":d==10?"*":d==11?"#":d.ToString(),ink);
            }
            int[] xs={1,31,62}, xe={23,54,85}, ys={1,31,62,93}, ye={23,54,85,116};
            for(int row=0;row<4;row++) for(int col=0;col<3;col++)
            {
                int digit=row<3?row*3+col+1:col==0?10:col==1?0:11;
                Rect rect=PuzzleRect(l+31+xs[col],t+24+ys[row],xe[col]-xs[col]+1,ye[row]-ys[row]+1);
                if(!art) GUI.Box(rect,digit==10?"*":digit==11?"#":digit.ToString());
                if(phoneResultUntil==0 && PuzzleClick(rect)) PhoneDigit(digit);
            }
            if(phoneResultUntil>0) PuzzleFrame(phoneCorrect?0x01000186:0x01000188,0,l+(phoneCorrect?46:82),t+156,17,9);
            if(phoneResultUntil==0 && FlatButton(new Rect(4,h-23,66,22),"Back")) { Play.CancelPuzzle(); phoneDigits.Clear(); }
            if(phoneResultUntil==0 && FlatButton(new Rect(w-70,h-23,66,22),"Clear")) phoneDigits.Clear();
        }

        private void DrawMap(float w, float h)
        {
            DrawFloorPlan(w, h);
        }

        private static void DrawMapMarker(Vector2 center, float size, int facing)
        {
            // This arrow is anchored in map space, not the room camera.
            // The same area/facing source can be projected onto the original map art later.
            int[] direction = Orphan3Exploration.FacingVector(facing);
            Vector2 forward = new Vector2(direction[0], direction[1]);
            Vector2 side = new Vector2(-forward.y, forward.x);
            var color = new Color(1f, .82f, .30f);
            for (int step = 0; step < 5; step++)
            {
                float offset = (2 - step) * size / 3f;
                float half = (step + 1) * size / 5f;
                Vector2 point = center + forward * offset;
                Rect strip = side.x != 0
                    ? new Rect(point.x - half, point.y - size / 6f, 2 * half, size / 3f + .15f)
                    : new Rect(point.x - size / 6f, point.y - half, size / 3f + .15f, 2 * half);
                Fill(strip, color);
            }
        }

        private void DrawNarrative(float w, float h)
        {
            int[] line = sequence[narrative];
            float boxHeight = 94;
            float y = h - boxHeight - 6;
            DrawTiledPanel(new Rect(8,y,w-16,boxHeight));
            DrawMessageText(new Rect(8 + DialogueTextInset, y + 8, w - DialogueTextInset - 28, 54), (line.Length > 1 && line[0] >= 0 ? runtime.Localization.Resolve(line[0]) + ":\n" : "") + runtime.Localization.Resolve(line[line.Length - 1]));
            bool skip = PanelButton(new Rect(DialogueTextInset, y + 68, 74, 21), "Skip");
            bool next = PanelButton(new Rect(w - 96, y + 68, 82, 21), "Continue");
            if (skip) { AudioUi("dialogue.skip"); FinishNarrative(); }
            else if (next) Advance();
        }

        private void DrawInspector(float x, float panelHeight)
        {
            if (visualInspector) { DrawVisualInspector(x,panelHeight); return; }
            if (markerInspector) { DrawMarkerInspector(x,panelHeight); return; }
            if (assetInspector) { DrawAssetInspector(x,panelHeight); return; }
            if (FlatButton(new Rect(x, 27, 124, 26), "Event view")) { eventView = true; ResetDiagnosticState(); }
            if (FlatButton(new Rect(x + 128, 27, 124, 26), "Fixed view")) { eventView = false; ResetDiagnosticState(); }
            showBounds = GUI.Toggle(new Rect(x, 57, 120, 23), showBounds, "Hit rectangles");
            applyTransforms = GUI.Toggle(new Rect(x + 120, 57, 135, 23), applyTransforms, "Transforms");
            GUI.Label(new Rect(x, 83, 120, 24), "Group " + groupIndex);
            if (FlatButton(new Rect(x + 122, 83, 61, 24), "Previous")) groupIndex = Mathf.Max(0, groupIndex - 1);
            if (FlatButton(new Rect(x + 187, 83, 65, 24), "Next")) groupIndex = Mathf.Min(254, groupIndex + 1);
            phoneCrop = GUI.Toggle(new Rect(x, 109, 124, 24), phoneCrop, "Phone crop");
            useNativeCorridorSurface = GUI.Toggle(new Rect(x + 128, 109, 124, 24), useNativeCorridorSurface, "Native surface");
            bool corrected = GUI.Toggle(new Rect(x, 136, 252, 23), runtime.Room.UseCorrectedDeepAnchors, "Corrected deep anchors");
            if (corrected != runtime.Room.UseCorrectedDeepAnchors)
            {
                runtime.Room.UseCorrectedDeepAnchors = corrected;
                runtime.Room.Rebuild(runtime.State);
                hidden.Clear();
                composedCorridor = null;
            }
            var layers = eventView ? runtime.Room.EventRoom : runtime.Room.Corridor;
            if (FlatButton(new Rect(x,162,252,23),"Visual settings / combat hitboxes")) visualInspector = true;
            showLiveDiagnostics = GUI.Toggle(new Rect(x,187,252,23), showLiveDiagnostics, "Show in-game debug readouts");
            bool combatDebug = CombatDebugOverlay.Enabled(2);
            bool nextCombatDebug = GUI.Toggle(new Rect(x, 211, 252, 23), combatDebug, "Show Combat Debug Text");
            if (nextCombatDebug != combatDebug) CombatDebugOverlay.SetEnabled(2, nextCombatDebug);
            bool pointerDebug = PointerDebugOverlay.Enabled(2);
            bool nextPointerDebug = GUI.Toggle(new Rect(x, 235, 252, 23), pointerDebug, "Show Pointer Position");
            if (nextPointerDebug != pointerDebug) PointerDebugOverlay.SetEnabled(2, nextPointerDebug);
            bool paperDebug = PaperConnectionDebugEnabled;
            bool nextPaperDebug = GUI.Toggle(new Rect(x, 259, 252, 23), paperDebug, "Show Paper Puzzle Connection Points");
            if (nextPaperDebug != paperDebug) SetPaperConnectionDebug(nextPaperDebug);
            float listHeight = Mathf.Max(18, panelHeight - 391);
            scroll = GUI.BeginScrollView(new Rect(x, 283, 252, listHeight), scroll, new Rect(0, 0, 232, layers.Count * 54));
            for (int i = 0; i < layers.Count; i++)
            {
                var layer = layers[i];
                float y = i * 54;
                bool visible = GUI.Toggle(new Rect(0, y, 230, 23), !hidden.Contains(layer), layer.Label);
                if (visible) hidden.Remove(layer); else hidden.Add(layer);
                GUI.Label(new Rect(16, y + 22, 215, 20), $"{layer.Descriptor:x8} / {layer.Animation:x8}");
            }
            GUI.EndScrollView();
            if (FlatButton(new Rect(x, panelHeight - 104, 124, 24), "Asset inspector")) assetInspector = true;
            if (FlatButton(new Rect(x+128, panelHeight - 104, 124, 24), "Map marker")) markerInspector = true;
            if (FlatButton(new Rect(x, panelHeight - 78, 124, 24), "Reset diagnostics")) ResetDiagnosticState();
            if (FlatButton(new Rect(x + 128, panelHeight - 78, 124, 24), "Export corridor PNG")) ExportCorridor();
            if (runtime.State.BattlePending >= 0 && narrative < 0 && !HasMessage)
            {
                if (FlatButton(new Rect(x, panelHeight - 52, 252, 24), "TEST ONLY: resolve encounter") && Play.CompleteEncounterForTesting())
                { ToggleDiagnostics(); PullSequence(); }
            }
            else if (runtime.State.PendingMode == 2)
            {
                if (FlatButton(new Rect(x, panelHeight - 52, 252, 24), "TEST ONLY: complete picture") && Play.CompletePictureForTesting())
                {
                    ToggleDiagnostics();
                    PullSequence();
                }
            }
            else if (!Modal && FlatButton(new Rect(x, panelHeight - 52, 252, 24), "Replay opening dialogue")) { sequence = runtime.OpeningNarrative; sequenceId = 4; narrative = 0; replayOnly = true; if (diagnostics) ToggleDiagnostics(); }
            if (FlatButton(new Rect(x, panelHeight - 26, 252, 24), "Clean view (F8)")) ToggleDiagnostics();
        }

        private void ExportCorridor()
        {
            try
            {
                var state = runtime.State;
                string stem = $"corridor_C{state.World}_D{state.Layout}_{state.Area}_{state.Facing}_{(runtime.Room.UseCorrectedDeepAnchors ? "corrected" : "legacy")}";
                string path = Path.Combine(runtime.LogDirectory, stem + ".png");
                File.WriteAllBytes(path, NativeCorridor(runtime.Room.Corridor).EncodeToPNG());
                status = "Exported " + stem + ".png";
            }
            catch (Exception ex) { status = "Corridor export failed: " + ex.Message; }
        }

        private void OnDisable()
        {
            Cursor.visible = true;
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused) Cursor.visible = true;
        }

        private void OnDestroy()
        {
            InterfacePalette.Clear();
            worldAtmosphere.Dispose();
            Cursor.visible = true;
            DisposeSequelSelector();
            DisposeCombatAudio();
            borrowedWeakPointArt?.Dispose();
            ClearRotatedMarkers();
            if (mapMarkerTexture != null) Destroy(mapMarkerTexture);
            if (hudIconBacking != null) Destroy(hudIconBacking);
            if (corridorSurface != null) Destroy(corridorSurface);
            notebookFrame?.Dispose();
            foreach (Texture2D texture in frames.Values) if (texture != null) Destroy(texture);
            foreach (Texture2D texture in atlases.Values) if (texture != null) Destroy(texture);
            frames.Clear();
            atlases.Clear();
        }
    }
}
