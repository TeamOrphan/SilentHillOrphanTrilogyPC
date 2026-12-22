using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using SilentHillPort.Core;
namespace SilentHillPort.Unity {
 public sealed partial class RoomPreview : MonoBehaviour {
  [Header("Orphan 2 Combat")]
  [SerializeField, Min(0f)]
  private float weakPointHitboxPadding = 8f;
  [SerializeField] private bool debugEnemyHealthBars;
  [SerializeField, Min(0f)] private float sequelGunRecoilPixels = 8f;
  [SerializeField, Min(0f)] private float sequelPipeRecoilPixels = 5f;
  [SerializeField, Min(0.01f)] private float sequelRecoilDuration = 0.15f;
  [SerializeField] private bool sequelDamageEffects = true;
  [SerializeField, Min(0.01f)] private float sequelBossAttackInterval = 1.75f;
  [SerializeField] private bool sequelBossPatrol = false;
  [SerializeField, Min(0f)] private float sequelBossSpeed = 30f;

  [Header("Orphan 2 Puzzles")]
  [SerializeField] private bool scalpelKeyboardControls = true;
  private RoomObjectState sequelPuzzleExit;
  private string missingPuzzleExitRoom;

  ScriptBootstrap cursorSettings;
  private GameRuntimeBase gameRuntime;
  private Orphan2PaletteDatabase paletteDatabase;

  private readonly Dictionary<(Texture2D, int), Texture2D> transformedRoomImages = new Dictionary<(Texture2D, int), Texture2D>();
  private bool drawingSequelRoom;
  private readonly Dictionary<string, Texture2D> temporaryHudIcons = new Dictionary<string, Texture2D>();
  private float SceneWidth => gameRuntime.IsSequel ? SceneDimension("s_screenWidth", 310) : 256;
  private float SceneHeight => gameRuntime.IsSequel ? SceneDimension("s_screenHeight", 270) : 256;
  private float SceneDimension(string key, int fallback)
  {
      int value = ScriptValue.Int(runtime.State.Get(key));
      return value > 0 ? value : fallback;
  }
  // Reserve both HUD wings before fitting the central canvas. Narrow windows
  // scale the complete layout instead of moving the controls over the room.
  private const float MinimumHudWing = 68f;
  private const float SideHudLayoutWidth = 256f + 2f * MinimumHudWing;
  private float DisplayScale => Mathf.Min(Screen.width / (gameRuntime.IsSequel || sideHud != null ? SideHudLayoutWidth : 256f), Screen.height / 256f);
  private float HudWing(float scale) => Mathf.Max(MinimumHudWing, (Screen.width / scale - 256f) / 2f);
  private bool FullSequelScene
  {
      get
      {
          string id = runtime.RoomId ?? "";
          return id.Length == 0 || id == "setup" || id == "control" || id == "control2" ||
              id.StartsWith("start", StringComparison.OrdinalIgnoreCase) ||
              id.StartsWith("end", StringComparison.OrdinalIgnoreCase) ||
              id == "lightWaitingRoomDrawing" ||
              id.IndexOf("map", StringComparison.OrdinalIgnoreCase) >= 0 ||
              id.IndexOf("puzzle", StringComparison.OrdinalIgnoreCase) >= 0;
      }
  }

  private float RoomScale => gameRuntime.IsSequel ? 256f / Mathf.Max(SceneWidth, SceneHeight) : 1f;
  private Vector2 RoomOrigin => new Vector2(
      (256f - SceneWidth * RoomScale) / 2f,
      (256f - SceneHeight * RoomScale) / 2f);

  private Vector2 ToRoom(Vector2 position)
  {
      return (position - RoomOrigin) / RoomScale;
  }

  private Vector2 ToDisplay(Vector2 position)
  {
      return position * RoomScale + RoomOrigin;
  }

  private bool InsideRoom(Vector2 position)
  {
      return new Rect(0, 0, 256, 256).Contains(position) &&
          new Rect(0, 0, SceneWidth, SceneHeight).Contains(ToRoom(position));
  }

  private readonly WorldAtmosphereRenderer worldAtmosphere = new WorldAtmosphereRenderer();
  private readonly AtmospherePresetNotice presetNotice = new AtmospherePresetNotice();

  private void DrawAtmosphericRoomObjects()
  {
      bool available = !startMenu && !inventoryOpen && !IsMapView && !FullSequelScene && !IsSequelPuzzle && PuzzleExitScript() == null && runtime.RoomId != "control" && runtime.Scheduler.Host.PendingUI?.Opcode != 55;
      worldAtmosphere.Begin(resourceRoot, gameRuntime.IsSequel ? 1 : 0, WorldKey() == "otherworld", runtime.Combat.Active && !runtime.DeathInProgress, available);
      try { DrawRoomObjects(); }
      finally { worldAtmosphere.End(new Rect(0, 0, 256, 256)); }
  }

  private void DrawViewportObjects()
  {
      if (!gameRuntime.IsSequel)
      {
          DrawAtmosphericRoomObjects();
          DrawEnhancedMarker();
          DrawEnhancedFeedback();
          DrawLegacyCriticalTiming();
          DrawGateSelection();
          return;
      }
      // Keep the GUI group and mouse coordinate system stationary.
      // Fit the complete logical scene using one uniform projection.
      drawingSequelRoom = true;
      try
      {
          DrawAtmosphericRoomObjects();
          DrawSequelDamageFeedback();
          DrawSequelEnemyHealth();
          DrawLegacyCriticalTiming();
      }
      finally { drawingSequelRoom = false; }
  }

  private void DrawSequelDamageFeedback()
  {
      if (!sequelDamageEffects || preparingRoom || dissolveRemaining > 0 ||
          !(runtime.Combat is Orphan2CombatRuntime combat) || combat.DamageStrength <= 0)
          return;

      // Draw only inside the projected room. The UI and mouse remain stationary.
      // The original image is loaded externally; a red flash is the fallback.
      float strength = (float)combat.DamageStrength;
      Rect roomRect = ProjectRoomRect(new Rect(0, 0, SceneWidth, SceneHeight));
      Color previous = GUI.color;
      try
      {
          Color color = combat.DamageColor == 0 ? Color.red : Rgb(combat.DamageColor);
          color.a = 0.32f * strength;
          GUI.color = color;
          GUI.DrawTexture(roomRect, white);
          if (!string.IsNullOrEmpty(combat.DamageGraphic) &&
              images.TryGetValue(combat.DamageGraphic, out var graphic))
          {
              GUI.color = new Color(1, 1, 1, 0.75f * strength);
              DrawFit(roomRect, graphic);
          }
      }
      finally { GUI.color = previous; }
  }

  private void DrawSequelEnemyHealth()
  {
      if (!debugEnemyHealthBars || preparingRoom || dissolveRemaining > 0 ||
          !(runtime.Combat is Orphan2CombatRuntime combat) || !combat.ShowEnemyHealth)
          return;

      // Fixed top-of-room debug overlay is readable even when the enemy moves
      // or the active body frame changes. It follows original HP, not animation.
      Rect roomRect = ProjectRoomRect(new Rect(0, 0, SceneWidth, SceneHeight));
      float fraction = Mathf.Clamp01((float)combat.EnemyHealth / Math.Max(1, combat.EnemyMaxHealth));
      var bar = new Rect(roomRect.center.x - 48, roomRect.y + 6, 96, 9);
      Color previous = GUI.color;
      try
      {
          GUI.color = new Color(0, 0, 0, 0.85f);
          GUI.DrawTexture(bar, white);
          GUI.color = new Color(0.75f, 0.16f, 0.12f, 1);
          GUI.DrawTexture(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * fraction, bar.height - 2), white);
          GUI.color = Color.white;
          var style = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 10 };
          style.normal.textColor = Color.white;
          string status = combat.ShowShotResult ? "  " + combat.LastShotResult : "";
          GUI.Label(new Rect(bar.center.x - 80, bar.yMax, 160, 18),
              "Enemy HP: " + combat.EnemyHealth + "/" + combat.EnemyMaxHealth + status, style);
      }
      finally { GUI.color = previous; }
  }

  private Rect ProjectRoomRect(Rect rect)
  {
      if (!drawingSequelRoom) return rect;
      Vector2 position = ToDisplay(rect.position);
      return new Rect(position.x, position.y, rect.width * RoomScale, rect.height * RoomScale);
  }

  // Transform the pixels once, rather than changing the GUI matrix inside a clipped group.
  private Texture2D TransformedRoomImage(Texture2D source, int mode, bool interfaceArt = false)
  {
      if (mode == 0 || mode < 0 || mode > 7) return interfaceArt ? InterfacePalette.TextureFor(source) : source;
      var key = (source, mode);
      if (transformedRoomImages.TryGetValue(key, out var cached)) return interfaceArt ? InterfacePalette.TextureFor(cached) : cached;
      int width = source.width;
      int height = source.height;
      bool swap = mode == 2 || mode == 3 || mode == 6 || mode == 7;
      int outputWidth = swap ? height : width;
      int outputHeight = swap ? width : height;
      var input = source.GetPixels32();
      var output = new Color32[input.Length];
      // Work in top-left coordinates, converting to Unity's bottom-left pixel storage.
      for (int y = 0; y < height; y++)
      {
          for (int x = 0; x < width; x++)
          {
              int tx = x;
              int ty = y;
              switch (mode)
              {
                  case 1: tx = width - 1 - x; break;
                  case 2: tx = height - 1 - y; ty = x; break;
                  case 3: tx = height - 1 - y; ty = width - 1 - x; break;
                  case 4: tx = width - 1 - x; ty = height - 1 - y; break;
                  case 5: ty = height - 1 - y; break;
                  case 6: tx = y; ty = width - 1 - x; break;
                  case 7: tx = y; ty = x; break;
              }
              output[(outputHeight - 1 - ty) * outputWidth + tx] = input[(height - 1 - y) * width + x];
          }
      }
      var texture = new Texture2D(outputWidth, outputHeight, TextureFormat.RGBA32, false);
      texture.filterMode = source.filterMode;
      texture.wrapMode = TextureWrapMode.Clamp;
      texture.SetPixels32(output);
      texture.Apply(false, !interfaceArt);
      transformedRoomImages.Add(key, texture);
      return interfaceArt ? InterfacePalette.TextureFor(texture) : texture;
  }

  Vector2 CursorOffset(string id){
   if(cursorSettings==null)cursorSettings=GetComponentInParent<ScriptBootstrap>();
   if(cursorSettings==null)return Vector2.zero;
   switch(id){
    case "cursorIdle":return cursorSettings.idleCursorOffset;
    case "cursorPoint":return cursorSettings.pointCursorOffset;
    case "haircross":return cursorSettings.crosshairCursorOffset;
    case "cs":case "ct":case "cu":
        return gameRuntime.IsSequel ? cursorSettings.crosshairCursorOffset : Vector2.zero;
    case "cursorBack":return cursorSettings.backCursorOffset;
    case "cursorForward":return cursorSettings.forwardCursorOffset;
    case "cursorUpStairsLeft":case "cursorDownStairsLeft":
    case "cursorForwardLeft":return cursorSettings.forwardLeftCursorOffset;
    case "cursorUpStairsRight":case "cursorDownStairsRight":
    case "cursorForwardRight":return cursorSettings.forwardRightCursorOffset;
    default:return Vector2.zero;
   }
  }
  string resourceRoot; bool replacementGraphics=true; readonly Dictionary<Texture,Vector2Int> logicalSizes=new Dictionary<Texture,Vector2Int>(); int W(Texture t)=>logicalSizes.TryGetValue(t,out var v)?v.x:t.width; int H(Texture t)=>logicalSizes.TryGetValue(t,out var v)?v.y:t.height;
  Texture2D Replacement(string path,Texture2D original){if(!replacementGraphics)return original;foreach(var candidate in ResourceResolver.Candidates(resourceRoot,Path.GetRelativePath(resourceRoot,path))){if(candidate==path)break;if(!File.Exists(candidate))continue;var t=new Texture2D(2,2,TextureFormat.RGBA32,false);try{if(t.LoadImage(File.ReadAllBytes(candidate))){logicalSizes[t]=new Vector2Int(original.width,original.height);t.filterMode=FilterMode.Bilinear;t.wrapMode=TextureWrapMode.Clamp;Destroy(original);return t;}}catch(Exception e){Debug.LogWarning(e.Message);}Destroy(t);}return original;}
  Texture2D sideHud, sequelLeftHud, sequelRightHud, titleDoll, titleLogo; bool cursorOverAction; float dissolveRemaining; bool preparingRoom; List<RoomObjectState> entryVisuals; const float DissolveDuration=0.30f; DialogueSkin dialogueSkin; RoomRuntime runtime; GameAudio audioPlayer; RoomDatabase debugRooms; ScriptDatabase debugScripts; bool debugMenu,startMenu,canContinue; bool audioOptions; bool optionsOpen,pauseOpen,confirmTitle; bool languageOpen,firstLanguage; float masterVolume=1; bool fullscreen; CheckpointStore saves; string saveError; LocalizationDatabase lan; AuditLog audit; StreamWriter trace; readonly Dictionary<string,Texture2D> images=new Dictionary<string,Texture2D>(StringComparer.Ordinal); readonly Dictionary<string,Vector2Int> anchors=new Dictionary<string,Vector2Int>(StringComparer.Ordinal); Texture2D white; double carry; string lastSnapshot; bool ready; RoomObjectState target,focus; bool inventoryOpen; string examineReturnRoom; int selectedItem,inventoryPage; string targetName, menuRoom; Vector2 inventoryScroll, dialogueScroll, clickOrigin, selectorCenter; long dialogueId=-1; readonly List<ItemView> items=new List<ItemView>();
  sealed class ItemView {public string Id,Name,Graphic;public int Quantity;public bool Special;}
  public void Initialize(string root,RoomDatabase rooms,ScriptDatabase scripts,LocalizationDatabase localization,GameRuntimeBase profile=null){gameRuntime=profile??new Orphan1GameRuntime();resourceRoot=root;LoadWorldMap();replacementGraphics=TrilogyPreferences.Graphics(gameRuntime.IsSequel ? 1 : 0);debugRooms=rooms;debugScripts=scripts;lan=localization;lan.PCKeyFormatter=PCKeyBindings.Format;audit=new AuditLog(root,"runtime",gameRuntime);trace=new StreamWriter(Path.Combine(audit.DirectoryPath,"room_trace.txt"),false){AutoFlush=true};if(gameRuntime.IsSequel){try{paletteDatabase=new Orphan2PaletteDatabase(root,s=>trace.WriteLine(s));}catch(Exception ex){trace.WriteLine("PALETTE unavailable: "+ex.Message);Debug.LogWarning("Orphan 2 palette data unavailable: "+ex.Message);}}var gfx=new AuditLog(root,"graphics",gameRuntime);var rows=new List<string>();var errors=new List<string>();foreach(var p in Directory.GetFiles(Path.Combine(root,gameRuntime.ResourceFolder,"gfx","transform0"),"*.png").OrderBy(x=>x,StringComparer.Ordinal)){var t=new Texture2D(2,2,TextureFormat.RGBA32,false);var bytes=File.ReadAllBytes(p);if(!t.LoadImage(bytes)){Destroy(t);errors.Add(p);continue;}t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;string id=Path.GetFileNameWithoutExtension(p);t=Replacement(p,t);if(!logicalSizes.ContainsKey(t))paletteDatabase?.Register(id,bytes);images.Add(id,t);var anchor=ReadAnchor(bytes);anchors.Add(id,anchor);rows.Add("{\"id\":"+ScriptValue.Json(id)+",\"width\":"+W(t)+",\"height\":"+H(t)+",\"anchorX\":"+anchor.x+",\"anchorY\":"+anchor.y+"}");}gfx.Write("database.json","["+string.Join(",\n",rows)+"]");foreach(var d in rooms.Rooms.Values)foreach(var o in d.Objects)if(o.Graphic!=null&&!images.ContainsKey(ScriptValue.Str(o.Graphic)))errors.Add(d.Id+":"+o.Index+" missing graphic "+o.Graphic);gfx.Write("errors.txt",string.Join("\n",errors));gfx.Write("summary.txt","Images: "+images.Count+"\nErrors: "+errors.Count);LoadSideHud(root);if(gameRuntime.IsSequel){LoadTemporaryHudIcons(root);LoadSequelInteractionIcons(root);}else LoadEnhancedCombatResources(root);LoadBorrowedSelector();titleDoll=LoadTitleGraphic(root,"splash.png");titleLogo=LoadTitleGraphic(root,"menu_logo.png");white=Texture2D.whiteTexture;LoadBorrowedNotebook();dialogueSkin=new DialogueSkin(images,W,H,borrowedNotebook,gameRuntime.IsSequel);runtime=gameRuntime.CreateRoom(rooms,scripts,lan,s=>trace.WriteLine(s));saves=gameRuntime.CreateCheckpoint(root,rooms,scripts);BindSave(runtime,false);audioPlayer=gameObject.AddComponent<GameAudio>();audioPlayer.Initialize(root,s=>trace.WriteLine(s),gameRuntime);audioPlayer.Replacements=PlayerPrefs.GetInt(gameRuntime.PreferencePrefix+"AudioReplacement",1)!=0;audioPlayer.MusicVolume=PlayerPrefs.GetFloat(gameRuntime.PreferencePrefix+"Music",1);audioPlayer.AmbienceVolume=PlayerPrefs.GetFloat(gameRuntime.PreferencePrefix+"Ambience",1);audioPlayer.EffectsVolume=PlayerPrefs.GetFloat(gameRuntime.PreferencePrefix+"Effects",1);audioPlayer.VoiceVolume=PlayerPrefs.GetFloat(gameRuntime.PreferencePrefix+"Voice",1);audioPlayer.VoiceEnabled=PlayerPrefs.GetInt(gameRuntime.PreferencePrefix+"VoiceEnabled",1)!=0;audioPlayer.PreloadMusic();runtime.Effects=audioPlayer.Handle;runtime.AudioHook=audioPlayer.Hook;runtime.Load("setup");ready=true;startMenu=true;firstLanguage=!PlayerPrefs.HasKey(gameRuntime.PreferencePrefix+"Language")||PlayerPrefs.GetString(gameRuntime.PreferencePrefix+"Language")!=lan.Language;languageOpen=firstLanguage;canContinue=saves.HasValidCheckpoint();masterVolume=Mathf.Clamp01(PlayerPrefs.GetFloat(gameRuntime.PreferencePrefix+"Volume",1));fullscreen=PlayerPrefs.GetInt(gameRuntime.PreferencePrefix+"Fullscreen",Screen.fullScreen?1:0)!=0;AudioListener.volume=masterVolume;Screen.fullScreen=fullscreen;}
  private readonly WorldPresentationState presentationWorld = new WorldPresentationState();
  private RoomRuntime worldOwner;
  private string loggedWorldRoom, loggedWorld;
  private readonly Dictionary<string, string> worldMap = new Dictionary<string, string>(StringComparer.Ordinal);

  private string WorldKey()
  {
      if (runtime == null) return null;
      // The sequel map is a separate temporary runtime; it must not change
      // the world of the suspended gameplay session.
      RoomRuntime owner = suspendedMapRoom ?? runtime;
      if (worldOwner != owner)
      {
          worldOwner = owner;
          presentationWorld.Reset();
          loggedWorldRoom = loggedWorld = null;
      }
      string room = owner.RoomId;
      string world = gameRuntime.IsSequel
          ? presentationWorld.ResolveOrphan2(room, owner.State.Get("lf"), worldMap)
          : presentationWorld.ResolveOrphan1(room, owner.History, worldMap);
      if (room != loggedWorldRoom || world != loggedWorld)
      {
          trace?.WriteLine("WORLD room=" + room + " world=" + world +
              (!gameRuntime.IsSequel && WorldPresentationState.ClassifyOrphan1(room) == null &&
               !WorldPresentationState.IsContextRoom(room) && !worldMap.ContainsKey(room ?? "") ? " (inherited/unclassified)" : ""));
          loggedWorldRoom = room;
          loggedWorld = world;
      }
      return world;
  }

  private void LoadWorldMap()
  {
      worldMap.Clear();
      var path = ResourceResolver.Resolve(resourceRoot, gameRuntime.Relative("audio/worlds.txt"));
      if (!File.Exists(path)) return;
      foreach (string line in File.ReadLines(path))
      {
          int equals = line.IndexOf('=');
          if (equals <= 0) continue;
          string room = line.Substring(0, equals).Trim();
          string world = line.Substring(equals + 1).Trim().ToLowerInvariant();
          if (room.Length > 0 && (world == WorldPresentationState.Normal || world == WorldPresentationState.Otherworld))
              worldMap[room] = world;
      }
  }

  private bool lastControllerTutorial;
  private string lastControllerFamily;
  void Update()
  {
      if (runtime == null) return;
      string menuContext = KeyboardMenuContext();
      PadContext padContext = startMenu && continueConfirmation ? PadContext.Confirmation : menuContext != null || pauseOpen || optionsOpen || startMenu || debugMenu || languageOpen ? PadContext.Menu :
          runtime.Scheduler.Host.PendingUI != null ? PadContext.Dialogue : inventoryOpen ? PadContext.Inventory : IsMapView ? PadContext.Map :
          runtime.Combat.Active ? PadContext.Combat : target != null ? PadContext.Interaction : IsSequelPuzzle || PuzzleExitScript() != null || runtime.RoomId == "gatePuzzle" ? PadContext.Puzzle : PadContext.Explore;
      PCGamepadInput.Sample(padContext, padContext==PadContext.Puzzle ? PuzzleView : menuContext);
      if (lastControllerTutorial != PCGamepadInput.Active || lastControllerFamily != ControllerPromptAssets.Family)
      {
          lastControllerTutorial = PCGamepadInput.Active; lastControllerFamily = ControllerPromptAssets.Family;
          runtime.Scheduler.Host.RefreshLanguage();
      }
      if (PCGamepadInput.MenuPressed && !startMenu && !optionsOpen && !languageOpen && !debugMenu) { pauseOpen = !pauseOpen; PCGamepadInput.ConsumePointer(); return; }
      var keys = PCKeyboardInput.Read();
      bool keyboardOwned = HandleGlobalKeyboard(keys);
      audioPlayer?.World(startMenu ? "menu" : WorldKey());
      audioPlayer?.CombatRadio(!startMenu && ready && runtime != null && runtime.Combat.Active && !runtime.DeathInProgress);
      audioPlayer?.SetPaused(debugMenu || pauseOpen || optionsOpen || languageOpen || !ready);
      if (startMenu || debugMenu || pauseOpen || optionsOpen || languageOpen || !ready) return;
      if (keys.AtmosphereCycle != 0 && !keyboardOwned && !inventoryOpen && !IsMapView && !preparingRoom &&
          dissolveRemaining <= 0 && !FullSequelScene && !IsSequelPuzzle && PuzzleExitScript() == null &&
          runtime.RoomId != "control" && runtime.RoomId != "control2" &&
          runtime.Scheduler.Host.PendingUI == null && !runtime.DeathInProgress)
          presetNotice.Cycle(resourceRoot, OptionGame, WorldKey() == "otherworld", keys.AtmosphereCycle);
      carry += Time.unscaledDeltaTime * 1000;
      long ms = (long)carry;
      carry -= ms;
      if (!preparingRoom && dissolveRemaining > 0)
      {
          dissolveRemaining = Mathf.Max(0, dissolveRemaining - Time.unscaledDeltaTime);
          return;
      }
      string before = runtime.RoomId;
      var priorRuntime = runtime;
      if (!keyboardOwned) keyboardOwned = HandleGameplayKeyboard(keys);
      // Map helpers own their transition presentation. Do not apply a second
      // dissolve when the suspended sequel room is restored.
      if (priorRuntime != runtime || before != runtime.RoomId)
      {
          before = runtime.RoomId;
          if (pauseOpen) return;
      }
      if (pauseOpen)
      {
          audioPlayer?.SetPaused(true);
          return;
      }
      bool cancelledAim = !keyboardOwned && PCGamepadInput.MouseDown(1) && runtime.Combat.TryCancelAim();
      if (runtime.Combat.Active && !cancelledAim)
      {
          float cs = DisplayScale;
          var mp = PCGamepadInput.MousePosition;
          float ax = (mp.x - (Screen.width - 256 * cs) / 2) / cs;
          float ay = (Screen.height - mp.y - (Screen.height - 256 * cs) / 2) / cs;
          runtime.Combat.TargetTest = CombatTargetHit;
          bool valid = !inventoryOpen && !runtime.ForegroundBusy && !preparingRoom &&
              ax >= 0 && ax < 256 && ay >= 0 && ay < 256;
          var roomAim = ToRoom(new Vector2(ax, ay));
          bool inRoom = valid && InsideRoom(new Vector2(ax, ay));
          runtime.Combat.Input((int)roomAim.x, (int)roomAim.y, inRoom, !keyboardOwned && PCGamepadInput.MouseDown(0));
          if (PCGamepadInput.Active && inRoom && PCGamepadInput.MouseDown(0)) PCGamepadInput.ConsumePointer();
      }
      if (!keyboardOwned && !cancelledAim)
      {
          if (gameRuntime.IsSequel && !PCGamepadInput.Active) HandleSequelMouseReload();
          else if (!PCGamepadInput.Active && PCGamepadInput.MouseDown(1) && target == null && !inventoryOpen &&
              !preparingRoom && !runtime.ForegroundBusy && !IsMapView)
              runtime.Combat.RequestReload();
      }
   if (runtime.Combat is Orphan2CombatRuntime movingCombat)
   {
       movingCombat.MotionBodyBounds = CombatMotionBodyBounds;
       movingCombat.MotionViewportWidth = SceneWidth;
       movingCombat.GunRecoilPixels = sequelGunRecoilPixels;
       movingCombat.PipeRecoilPixels = sequelPipeRecoilPixels;
       movingCombat.RecoilDuration = sequelRecoilDuration;
       movingCombat.Controller.BossAttackInterval = sequelBossAttackInterval;
       movingCombat.BossPatrolEnabled = sequelBossPatrol;
       movingCombat.BossPatrolSpeed = sequelBossSpeed;
   }
   ApplyEnhancedCombatSettings(runtime);
   runtime.Tick(ms);
   if (runtime is Orphan2RoomRuntime sequelRoom && runtime.Error == null && sequelRoom.ConsumeTitleRequest())
   {
       ReturnToTitle();
       return;
   }
   if((runtime.RoomId=="game_end"||gameRuntime.IsSequel&&runtime.RoomId=="endGame")&&runtime.PresentationReady&&!runtime.ForegroundBusy&&runtime.Error==null){ReturnToTitle();audioPlayer?.UIHook("story.ending");return;}if(examineReturnRoom!=null&&IsDocumentReaction(runtime.Scheduler.Host.PendingUI))ClearInventoryExamineReturn();if(before!=runtime.RoomId){ClearInventoryExamineReturn();entryVisuals=null;preparingRoom=true;dissolveRemaining=0;target=focus=null;inventoryOpen=false;return;}if(preparingRoom){var entryRequest=runtime.Scheduler.Host.PendingUI;if(runtime.PresentationReady||runtime.DeathInProgress||entryRequest!=null&&entryRequest.Opcode!=55){entryVisuals=runtime.PresentationReady||runtime.DeathInProgress?null:runtime.PreviewEntryVisuals();preparingRoom=false;dissolveRemaining=DissolveDuration;}}if(runtime.PresentationReady)entryVisuals=null;else if(entryVisuals!=null&&runtime.Scheduler.Host.PendingUI!=null)entryVisuals=runtime.PreviewEntryVisuals();RestoreInventoryAfterExamine();if(runtime.ForegroundBusy||IsMapView||menuRoom!=runtime.RoomId){target=null;inventoryOpen=false;if(menuRoom!=runtime.RoomId&&runtime.RoomId!="puzzleNamePlate")focus=null;}string snapshot=runtime.State.Snapshot();if(suspendedMapRoom==null&&snapshot!=lastSnapshot){audit.Write("room_state.json",snapshot);lastSnapshot=snapshot;}if(runtime.Error!=null){audit.Write("room_error.txt",runtime.Error);Debug.LogError(runtime.Error);ready=false;}}
  void BindSave(RoomRuntime r,bool debug){ApplyEnhancedCombatSettings(r);r.Checkpoint=c=>{if(!saves.SupportsSaving){trace.WriteLine("Checkpoint not implemented: "+c.Script.Id);return;}try{if(debug)audit.Write("debug_checkpoint.json",r.State.Snapshot());else{saves.Write(r,c);audioPlayer?.Hook("save.checkpoint");trace.WriteLine("CHECKPOINT saved "+c.Script.Id);}}catch(Exception ex){audioPlayer?.Hook("save.fail");trace.WriteLine("CHECKPOINT FAILED "+ex);Debug.LogException(ex);r.ShowNotice(T("Checkpoint could not be saved."));}};}
  string T(string key)=>PCInterfaceLocalization.Resolve(lan.Language,key);
  void MenuPanel(string title){dialogueSkin.SymmetricFrame(new Rect(8,8,240,240),runtime.State);var style=dialogueSkin.Text(runtime.State,true);style.alignment=TextAnchor.MiddleCenter;GUI.Label(new Rect(16,18,224,24),T(title),style);}
  Texture2D LoadTitleGraphic(string root,string name){
   foreach(var path in new[]{Path.Combine(root,gameRuntime.IsSequel?"sh2":"","gfx",name),Path.Combine(root,gameRuntime.ResourceFolder,"gfx",name)}){
    if(!File.Exists(path))continue;var t=new Texture2D(2,2,TextureFormat.RGBA32,false);
    if(!t.LoadImage(File.ReadAllBytes(path))){Destroy(t);continue;}
    t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;return Replacement(path,t);
   }trace.WriteLine("TITLE missing graphic "+name);return null;
  }
  void DrawTitleScreen()
  {
      float scale = Screen.height / 256f;
      float width = Screen.width / scale;
      GUI.matrix = Matrix4x4.TRS(Vector3.zero, Quaternion.identity, new Vector3(scale, scale, 1));
      var oldColor = GUI.color;
      GUI.color = new Color32(1, 0, 0, 255);
      GUI.DrawTexture(new Rect(0, 0, width, 256), white);
      GUI.color = oldColor;

      float dollWidth = titleDoll != null ? 256f * W(titleDoll) / H(titleDoll) : 0;
      if (gameRuntime.IsSequel) dollWidth = Mathf.Min(dollWidth, width * .56f);
      if (titleDoll != null)
      {
          var splashRect = new Rect(width - dollWidth, 0, dollWidth, 256);
          if (gameRuntime.IsSequel)
              GUI.DrawTexture(splashRect, titleDoll, ScaleMode.ScaleToFit);
          else
              GUI.DrawTextureWithTexCoords(splashRect, titleDoll, new Rect(1, 0, -1, 1));
      }
      float available = Mathf.Max(1, width - dollWidth);
      float menuScale = Mathf.Min(1, available / 256f);
      float center = Mathf.Clamp(width * .30f, 128 * menuScale, available - 128 * menuScale);
      GUI.matrix = Matrix4x4.TRS(new Vector3((center - 128 * menuScale) * scale, (256 - 256 * menuScale) * scale / 2, 0),
          Quaternion.identity, new Vector3(scale * menuScale, scale * menuScale, 1));
      DrawStartMenu();
  }

  void DrawStartMenu()
  {
      if(continueConfirmation){DrawContinueConfirmation();return;}
      float buttonOffset = gameRuntime.IsSequel ? 14f : 0f;
      if (titleLogo != null)
      {
          float w = 200, h = w * H(titleLogo) / W(titleLogo);
          if (gameRuntime.IsSequel && h > 64)
          {
              w *= 64 / h;
              h = 64;
          }
          GUI.DrawTexture(new Rect((256 - w) / 2, 12, w, h), titleLogo);
      }
      else
      {
          var title = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontSize = 18 };
          title.normal.textColor = Color.white;
          GUI.Label(new Rect(0, 12, 256, 40), gameRuntime.IsSequel ? "Silent Hill Orphan 2" : "Silent Hill Orphan", title);
      }
      bool previousEnabled = GUI.enabled;
      GUI.enabled = previousEnabled && canContinue;
      bool continueClicked = ActionButton(new Rect(58, 70 + buttonOffset, 140, 24), new GUIContent(T("Continue")), "");
      GUI.enabled = previousEnabled;
      if (continueClicked)
      {
          OpenContinueConfirmation();
          return;
      }
      if (ActionButton(new Rect(58, 100 + buttonOffset, 140, 24), T("New Game")))
      {
          startMenu = false;
          entryVisuals = null;
          preparingRoom = true;
          saveError = null;
      }
      if (ActionButton(new Rect(58, 130 + buttonOffset, 140, 24), T("Options"))) optionsOpen = true;
      if (ActionButton(new Rect(58, 160 + buttonOffset, 140, 24), T("Quit"))) GetComponentInParent<ScriptBootstrap>().ReturnToSelection();
      var note = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, wordWrap = true, fontSize = 10 };
      note.normal.textColor = Color.white;
      GUI.Label(new Rect(24, 196 + buttonOffset, 208, 54 - buttonOffset), T(saveError) ??
          (canContinue ? T("New Game replaces the checkpoint only when a new checkpoint is reached.") : T("No valid checkpoint available.")), note);
  }

  bool continueConfirmation;
  string continueCharacter, continueRoom;
  void OpenContinueConfirmation()
  {
      if(!saves.TryPreview(out var key,out continueRoom))
      {
          canContinue=false;saveError="Unable to load checkpoint. New Game is available.";
          audioPlayer?.UIHook("load.fail");return;
      }
      try { continueCharacter=string.IsNullOrEmpty(key)||key=="0" ? T("Unknown") : Resolve(key); }
      catch(Exception) { continueCharacter=T("Unknown"); }
      if(string.IsNullOrEmpty(continueCharacter))continueCharacter=T("Unknown");
      continueConfirmation=true;
      PCGamepadInput.ConsumePointer();
  }
  void DrawContinueConfirmation()
  {
      dialogueSkin.Frame(new Rect(8,60,240,136),runtime.State);
      var header=dialogueSkin.Text(runtime.State,true);
      header.alignment=TextAnchor.MiddleCenter;
      GUI.Label(new Rect(28,69,200,22),T("Continue checkpoint?"),header);
      var style=dialogueSkin.Text(runtime.State);
      style.alignment=TextAnchor.MiddleCenter;
      GUI.Label(new Rect(28,97,200,24),T("Character: ")+continueCharacter,style);
      GUI.Label(new Rect(28,124,200,24),T("Room: ")+continueRoom,style);
      if(PCGamepadInput.Active)
      {
          PCGamepadInput.Prompt(new Rect(22,158,104,26),PadGlyph.East,T("Cancel"),style);
          PCGamepadInput.Prompt(new Rect(130,158,104,26),PadGlyph.South,T("Continue"),style);
      }
      else
      {
          if(ActionButton(new Rect(22,158,104,26),T("Cancel")))continueConfirmation=false;
          else if(ActionButton(new Rect(130,158,104,26),T("Continue")))ConfirmContinue();
      }
  }
  void ConfirmContinue()
  {
      continueConfirmation=false;
      PCGamepadInput.ConsumePointer();
      try
          {
              var next = gameRuntime.CreateRoom(debugRooms, debugScripts, lan, s => trace.WriteLine(s));
              saves.Restore(next);
              runtime.Scheduler.Cancel();
              runtime = next;
              entryVisuals = null;
              preparingRoom = true;
              dissolveRemaining = 0;
              BindSave(runtime, false);
              audioPlayer.Stop();
              runtime.Effects = audioPlayer.Handle;
              runtime.AudioHook = audioPlayer.Hook;
              startMenu = false;
              saveError = null;
              audioPlayer.UIHook("ui.menu.continue", "save.load", "ui.select");
              trace.WriteLine("CHECKPOINT restored " + runtime.RoomId);
          }
          catch (Exception ex)
          {
              canContinue = false;
              saveError = "Unable to load checkpoint. New Game is available.";
              audioPlayer?.UIHook("load.fail");
              trace.WriteLine("RESTORE FAILED " + ex);
              Debug.LogException(ex);
          }
  }

  void SavePreferences(){PlayerPrefs.SetFloat(gameRuntime.PreferencePrefix+"Voice",audioPlayer.VoiceVolume);PlayerPrefs.SetInt(gameRuntime.PreferencePrefix+"VoiceEnabled",audioPlayer.VoiceEnabled?1:0);PlayerPrefs.SetFloat(gameRuntime.PreferencePrefix+"Music",audioPlayer.MusicVolume);PlayerPrefs.SetFloat(gameRuntime.PreferencePrefix+"Ambience",audioPlayer.AmbienceVolume);PlayerPrefs.SetFloat(gameRuntime.PreferencePrefix+"Effects",audioPlayer.EffectsVolume);PlayerPrefs.SetInt(gameRuntime.PreferencePrefix+"AudioReplacement",audioPlayer.ReplacementPreference?1:0);PlayerPrefs.SetFloat(gameRuntime.PreferencePrefix+"Volume",masterVolume);PlayerPrefs.SetInt(gameRuntime.PreferencePrefix+"Fullscreen",fullscreen?1:0);PlayerPrefs.Save();}
  static readonly string[] LanguageIds={"en","de","es","fr","it","pt"};
  static readonly string[] LanguageNames={"English","Deutsch","Español","Français","Italiano","Português"};
  static string LanguageName(string id){int i=Array.IndexOf(LanguageIds,id);return i<0?id:LanguageNames[i];}
  void DrawLanguageMenu(){MenuPanel(firstLanguage?"Language / Sprache / Idioma": "Language");for(int i=0;i<LanguageIds.Length;i++){string id=LanguageIds[i];bool enabled=GUI.enabled;GUI.enabled=enabled&&lan.HasLanguage(id);bool clicked=ActionButton(new Rect(28,46+i*25,200,22),new GUIContent(LanguageNames[i]+(id==lan.Language?" *":"")),"ui.language.change");GUI.enabled=enabled;if(clicked&&lan.SelectLanguage(id)){runtime.Scheduler.Host.RefreshLanguage();foreach(var item in items)item.Name=Resolve(runtime.Query(item.Id,1,item.Id));PlayerPrefs.SetString(gameRuntime.PreferencePrefix+"Language",id);PlayerPrefs.Save();firstLanguage=false;languageOpen=false;return;}}if(!firstLanguage&&ActionButton(new Rect(28,207,200,24),T("Back")))languageOpen=false;}
  float VolumeRow(string key,float value,int y){var style=dialogueSkin.Text(runtime.State);GUI.Label(new Rect(24,y,140,20),T(key)+" "+Mathf.RoundToInt(value*100)+"%",style);if(ActionButton(new Rect(166,y,30,20),"-"))value=Mathf.Max(0,value-.1f);if(ActionButton(new Rect(198,y,30,20),"+"))value=Mathf.Min(1,value+.1f);return value;}
  void DrawPause(){MenuPanel(confirmTitle?T("Return to title?"):T("Paused"));if(confirmTitle){GUI.Label(new Rect(24,54,208,58),T("Progress since the last checkpoint will be lost."),dialogueSkin.Text(runtime.State));if(ActionButton(new Rect(28,122,200,28),T("Return to title")))ReturnToTitle();if(ActionButton(new Rect(28,162,200,28),T("Cancel")))confirmTitle=false;return;}if(ActionButton(new Rect(28,58,200,30),T("Resume")))pauseOpen=false;if(ActionButton(new Rect(28,98,200,30),T("Options")))optionsOpen=true;if(ActionButton(new Rect(28,138,200,30),T("Return to title")))confirmTitle=true;}
  void ReturnToTitle(){continueConfirmation=false;CloseControls();SetOptionPage(0);if(suspendedMapRoom!=null)CloseSequelMap();presentationWorld.Reset();var next=gameRuntime.CreateRoom(debugRooms,debugScripts,lan,s=>trace.WriteLine(s));next.Load("setup");runtime.Scheduler.Cancel();audioPlayer.Stop();runtime=next;BindSave(runtime,false);runtime.Effects=audioPlayer.Handle;runtime.AudioHook=audioPlayer.Hook;entryVisuals=null;preparingRoom=false;dissolveRemaining=0;target=focus=null;inventoryOpen=false;ClearInventoryExamineReturn();items.Clear();menuRoom=null;dialogueId=-1;dialogueScroll=inventoryScroll=Vector2.zero;carry=0;lastSnapshot=null;ready=true;pauseOpen=confirmTitle=optionsOpen=debugMenu=false;startMenu=true;saveError=null;canContinue=saves.HasValidCheckpoint();}
  void DrawDebugMenu()
  {
      int game = gameRuntime.IsSequel ? 1 : 0;
      GUI.Box(new Rect(8, 8, 240, 240), gameRuntime.IsSequel ? "Orphan 2 Experimental Debug" : T("Debug scenario jump (resets run)"));
      GUI.Label(new Rect(16, 28, 224, 18), "Room: " + runtime.RoomId + " / " + WorldKey());
      if (gameRuntime.IsSequel)
      {
          GUI.Label(new Rect(16, 46, 224, 46), runtime.Error ?? "See GameData/log/sh2/runtime/room_trace.txt",
              new GUIStyle(GUI.skin.label) { wordWrap = true });
          if (runtime is Orphan2RoomRuntime sequelRoom && runtime.Combat is Orphan2CombatRuntime sequelCombat)
          {
              if (ActionButton(new Rect(20, 94, 216, 25), "Enemy Health Bars: " + (debugEnemyHealthBars ? "ON" : "OFF")))
                  debugEnemyHealthBars = !debugEnemyHealthBars;
              bool oldEnabled = GUI.enabled;
              GUI.enabled = oldEnabled && sequelCombat.CanToggleDebugBypass && !IsMapView;
              if (ActionButton(new Rect(20, 123, 216, 25), "Combat Bypass: " + (sequelCombat.DebugBypass ? "ON" : "OFF")))
                  sequelRoom.ToggleCombatBypass();
              GUI.enabled = oldEnabled;
          }
      }
      else
      {
          GUI.Label(new Rect(16, 46, 224, 30), T("Fresh scenario; prior equipment recovered from backpack."),
              new GUIStyle(GUI.skin.label) { wordWrap = true, fontSize = 10 });
          if (ActionButton(new Rect(20, 76, 216, 23), "Ben")) JumpScenario(0);
          if (ActionButton(new Rect(20, 102, 216, 23), "Moon")) JumpScenario(1);
          if (ActionButton(new Rect(20, 128, 216, 23), "Karen")) JumpScenario(2);
          if (EnhancedCombatAvailable && ActionButton(new Rect(20, 154, 216, 23),
              "Enemy Health Bars: " + (debugEnemyHealthBars ? "ON" : "OFF")))
              debugEnemyHealthBars = !debugEnemyHealthBars;
      }
      if (ActionButton(new Rect(20, 179, 216, 19), CombatDebugOverlay.ToggleLabel(game)))
          CombatDebugOverlay.Toggle(game);
      if (ActionButton(new Rect(20, 201, 216, 19), PointerDebugOverlay.ToggleLabel(game)))
          PointerDebugOverlay.Toggle(game);
      if (ActionButton(new Rect(20, 223, 216, 19), "Close / F8")) debugMenu = false;
  }
  void JumpScenario(int scenario){try{ClearInventoryExamineReturn();var next=gameRuntime.CreateRoom(debugRooms,debugScripts,lan,s=>trace.WriteLine(s));trace.WriteLine("DEBUG JUMP scenario="+scenario);ScenarioJump.Initialize(next,debugScripts,scenario);runtime.Scheduler.Cancel();runtime=next;entryVisuals=null;preparingRoom=true;dissolveRemaining=0;audioPlayer?.Stop();runtime.Effects=audioPlayer.Handle;runtime.AudioHook=audioPlayer.Hook;BindSave(runtime,true);target=focus=null;inventoryOpen=false;items.Clear();menuRoom=null;inventoryScroll=dialogueScroll=Vector2.zero;dialogueId=-1;carry=0;lastSnapshot=null;ready=true;debugMenu=false;audit.Write("debug_start_state.json",runtime.State.Snapshot());}catch(Exception ex){trace.WriteLine("DEBUG JUMP FAILED "+ex);Debug.LogException(ex);}}
  static int ReadInt(byte[] b,int p)=>unchecked((int)(((uint)b[p]<<24)|((uint)b[p+1]<<16)|((uint)b[p+2]<<8)|b[p+3]));
  static Vector2Int ReadAnchor(byte[] b){for(int p=8;p<=b.Length-12;){int n=ReadInt(b,p);if(n<0||n>b.Length-p-12)throw new InvalidDataException("Invalid PNG chunk");if(b[p+4]==111&&b[p+5]==70&&b[p+6]==70&&b[p+7]==115){if(n!=9||b[p+16]!=0)throw new InvalidDataException("Invalid pixel anchor");return new Vector2Int(ReadInt(b,p+8),ReadInt(b,p+12));}p+=n+12;}throw new InvalidDataException("Missing PNG oFFs anchor");}
  void DrawFit(Rect r,Texture t){float k=Mathf.Min(r.width/W(t),r.height/H(t));GUI.DrawTexture(new Rect(r.center.x-W(t)*k/2,r.center.y-H(t)*k/2,W(t)*k,H(t)*k),t);}
  void DrawImage(object id,int x,int y,int transform){if(id==null)return;string key=ScriptValue.Str(id);if(!images.TryGetValue(key,out var t))return;if(drawingSequelRoom&&paletteDatabase!=null)t=paletteDatabase.Resolve(key,runtime.State,t);var a=anchors[key];int w=W(t),h=H(t),ax=a.x,ay=a.y;int dx=ax,dy=ay;
   switch(transform){case 1:dx=w-ax;break;case 2:dx=h-ay;dy=ax;break;case 3:dx=h-ay;dy=w-ax;break;case 4:dx=w-ax;dy=h-ay;break;case 5:dy=h-ay;break;case 6:dx=ay;dy=w-ax;break;case 7:dx=ay;dy=ax;break;}
   bool interfaceArt = key == "OMS_menu" || key == "OMS_symbols";
   bool swap=transform==2||transform==3||transform==6||transform==7;float cx=x-dx+(swap?h:w)/2f,cy=y-dy+(swap?w:h)/2f;if (drawingSequelRoom)
   {
       var bounds = new Rect(x - dx, y - dy, swap ? h : w, swap ? w : h);
       worldAtmosphere.Draw(ProjectRoomRect(bounds), TransformedRoomImage(t, transform, interfaceArt));
       return;
   }
   if (worldAtmosphere.Capturing)
   {
       worldAtmosphere.Draw(new Rect(x - dx, y - dy, swap ? h : w, swap ? w : h), TransformedRoomImage(t, transform, interfaceArt));
       return;
   }
   if (DrawExpandedMapFrame(t, new Rect(x - dx, y - dy, swap ? h : w, swap ? w : h), transform)) return;
   var old=GUI.matrix;var center=new Vector2(cx,cy);
   switch(transform){case 1:GUIUtility.ScaleAroundPivot(new Vector2(-1,1),center);break;case 2:GUIUtility.RotateAroundPivot(90,center);break;case 3:GUIUtility.RotateAroundPivot(90,center);GUIUtility.ScaleAroundPivot(new Vector2(-1,1),center);break;case 4:GUIUtility.RotateAroundPivot(180,center);break;case 5:GUIUtility.ScaleAroundPivot(new Vector2(1,-1),center);break;case 6:GUIUtility.RotateAroundPivot(-90,center);break;case 7:GUIUtility.RotateAroundPivot(90,center);GUIUtility.ScaleAroundPivot(new Vector2(1,-1),center);break;}
   GUI.DrawTexture(ProjectRoomRect(new Rect(cx-w/2f,cy-h/2f,w,h)),interfaceArt ? InterfacePalette.TextureFor(t) : t);GUI.matrix=old;}
  void DrawObject(RoomObjectState o){var d=o.Definition;if(d.Type==4&&o.Active){if(runtime.RoomId=="gatePuzzle"&&d.Index>=5&&d.Index<=8)return;var old=GUI.color;GUI.color=Rgb(o.Color);// Full-room black masks use byte-sized dimensions (255 cannot cover 256 pixels).
   // Extend only near-full-room black masks, leaving puzzle rectangles unchanged.
   float maskWidth=d.A,maskHeight=d.B;
   if((o.Color&0xffffff)==0&&d.X<=1&&d.Y<=1&&d.X+d.A>=255&&d.Y+d.B>=255){maskWidth=SceneWidth-d.X;maskHeight=SceneHeight-d.Y;}
   worldAtmosphere.Draw(ProjectRoomRect(new Rect(d.X,d.Y,maskWidth,maskHeight)),white);GUI.color=old;return;}if(d.Type!=1)return;if(!gameRuntime.IsSequel&&d.Script=="2l"){if(!IsMapView||runtime.State.Quantity("3d")<=0||runtime.State.Get("var_floor")!=runtime.RoomId )return;}else if(!o.Active&&(gameRuntime.IsSequel||d.Script!="2t"))return;VisitObjectFrames(o,DrawImage);if(o.Active&&o.Overlay&&o.OverlayTiles is object[] tiles&&tiles.Length>=3&&images.TryGetValue(ScriptValue.Str(tiles[0]),out var tile)){int start=ScriptValue.Int(tiles[1])-1,count=Math.Min(256,ScriptValue.Int(tiles[2]));for(int i=0;i<count;i++)worldAtmosphere.Draw(ProjectRoomRect(new Rect(d.X+CombatMovementOffset(o)+(o.Horizontal?(start+i)*W(tile):0),d.Y+(o.Horizontal?0:(start+i)*H(tile)),W(tile),H(tile))),tile);}}
  private RoomRuntime suspendedVisualRoom;
  private ScriptExecutionContext suspendedVisualContext;
  private int suspendedVisualPosition;
  private string suspendedVisualState;
  private List<RoomObjectState> suspendedVisuals;

  private List<RoomObjectState> GetSuspendedVisuals()
  {
      var context = runtime.Scheduler.Active;
      string state = runtime.State.Snapshot();
      if (suspendedVisualRoom != runtime || suspendedVisualContext != context ||
          suspendedVisualPosition != context.Position || suspendedVisualState != state)
      {
          suspendedVisuals = runtime.PreviewEntryVisuals();
          suspendedVisualRoom = runtime;
          suspendedVisualContext = context;
          suspendedVisualPosition = context.Position;
          suspendedVisualState = state;
      }
      return suspendedVisuals;
  }

  void DrawRoomObjects(){
   var objects = entryVisuals ?? runtime.Objects;
   // The foreground script can change puzzle variables and then wait before
   // the regular callback pass runs. Evaluate visual properties on a copy,
   // leaving the real continuation and room objects untouched.
   if (!preparingRoom && runtime.State.Dirty &&
       runtime.Scheduler.Active != null)
   {
       objects = GetSuspendedVisuals();
   }
   if (gameRuntime.IsSequel && DrawSequelTutorialObjects(objects)) return;
   // The original control room uses a separate symbols layer (object gh).
   // During the selector tutorial, draw that layer last, above the highlight.
   bool selectorTutorial=!gameRuntime.IsSequel&&runtime.RoomId=="control"&&ScriptValue.Int(runtime.State.Get("ql"))>=0&&ScriptValue.Int(runtime.State.Get("ql"))<=4;
   RoomObjectState symbols=null;
   PrepareExpandedMap(objects);
   try
   {
       foreach (var o in objects)
       {
           if (selectorTutorial && o.Definition.Script == "gh") { symbols = o; continue; }
           DrawEnhancedObject(o);
       }
       if (symbols != null) DrawImage("OMS_symbols", symbols.Definition.X, symbols.Definition.Y, symbols.Definition.A);
   }
   finally { expandedMap = mapBase = null; }
  }
  private int CombatMovementOffset(RoomObjectState item)
  {
      if (runtime.Combat is Orphan2CombatRuntime sequel) return sequel.MovementOffsetX(item);
      if (runtime.Combat is Orphan1CombatRuntime original) return original.Enhanced.OffsetX(item);
      return 0;
  }

  void VisitObjectFrames(RoomObjectState o, Action<object, int, int, int> visit,
      bool includeCombatOffset = true)
  {
      var d = o.Definition;
      int x = d.X + (includeCombatOffset ? CombatMovementOffset(o) : 0);
      int y = d.Y;
      if (includeCombatOffset && runtime.Combat is Orphan1CombatRuntime original)
          y += original.Enhanced.OffsetY(o, original.PresentationTime(runtime.Scheduler.Now));
      int phaseChannel = includeCombatOffset ? EnhancedAnimationChannel(o) : 0;
      bool animated = false;
      for (int ch = 0; ch < 7; ch++)
      {
          var a = o.Animations[ch];
          if (a == null || a.Length == 0 || ch != phaseChannel && (ch != 6 || o.Repetitions <= 0))
              continue;
          long total = 0;
          for (int i = 1; i < a.Length; i += 4)
              total += Math.Abs((long)ScriptValue.Int(a[i]));
          if (total <= 0) continue;
          long elapsed = phaseChannel > 0 && ch == phaseChannel ? EnhancedAnimationElapsed() : d.Script == "2t" && ch == 6
              ? ScriptValue.Int(runtime.State.Get("pc_painting_elapsed"))
              : Math.Max(0, runtime.Combat.ObjectPresentationTime(o, runtime.Scheduler.Now) - o.AnimationStart[ch]);
          if (ch == 6 && elapsed >= total * o.Repetitions) continue;
          long at = elapsed % total;
          for (int i = 0; i < a.Length; i += 4)
          {
              long dur = Math.Abs((long)ScriptValue.Int(a[i + 1]));
              if (at < dur)
              {
                  visit(a[i], x + ScriptValue.Int(a[i + 2]), y + ScriptValue.Int(a[i + 3]), d.A);
                  animated = true;
                  break;
              }
              at -= dur;
          }
      }
      if (!animated && o.Active) visit(o.Graphic, x, y, d.A);
  }

  private bool TryCombatFrameBounds(object id, int x, int y, int transform, out Rect bounds)
  {
      bounds = default;
      if (id == null || !images.TryGetValue(ScriptValue.Str(id), out var t)) return false;
      var a = anchors[ScriptValue.Str(id)];
      int w = W(t), h = H(t), dx = a.x, dy = a.y;
      switch (transform)
      {
          case 1: dx = w - a.x; break;
          case 2: dx = h - a.y; dy = a.x; break;
          case 3: dx = h - a.y; dy = w - a.x; break;
          case 4: dx = w - a.x; dy = h - a.y; break;
          case 5: dy = h - a.y; break;
          case 6: dx = a.y; dy = w - a.x; break;
          case 7: dx = a.y; dy = a.x; break;
      }
      bool swap = transform == 2 || transform == 3 || transform == 6 || transform == 7;
      bounds = new Rect(x - dx, y - dy, swap ? h : w, swap ? w : h);
      return true;
  }

  private (int Left, int Right)? CombatMotionBodyBounds(RoomObjectState body)
  {
      // Include all idle body frames, not just the currently displayed frame,
      // so a slightly wider idle pose cannot cross the wall at the turn.
      int left = int.MaxValue, right = int.MinValue;
      void Include(object id, int x, int y, int transform)
      {
          if (!TryCombatFrameBounds(id, x, y, transform, out var bounds)) return;
          left = Math.Min(left, Mathf.FloorToInt(bounds.xMin));
          right = Math.Max(right, Mathf.CeilToInt(bounds.xMax));
      }
      VisitObjectFrames(body, Include, false);
      var d = body.Definition;
      var frames = body.Animations[0];
      if (frames != null)
      {
          for (int i = 0; i < frames.Length; i += 4)
              Include(frames[i], d.X + ScriptValue.Int(frames[i + 2]),
                  d.Y + ScriptValue.Int(frames[i + 3]), d.A);
      }
      return left < right ? (left, right) : ((int Left, int Right)?)null;
  }

  bool CombatTargetHit(RoomObjectState o)
  {
      if (runtime.Combat is Orphan1CombatRuntime original)
      {
          bool? enhanced = EnhancedTargetHit(original);
          if (enhanced.HasValue) return enhanced.Value;
      }
      bool hit = false;
      var aim = new Vector2(runtime.Combat.AimX, runtime.Combat.AimY);
      VisitObjectFrames(o, (id, x, y, transform) =>
      {
          if (!TryCombatFrameBounds(id, x, y, transform, out var bounds)) return;
          // Only the sequel's visible weak points use the forgiving bounds.
          // Net targeting is handled separately by the controller.
          if (gameRuntime.IsSequel)
          {
              float padding = Mathf.Max(0f, weakPointHitboxPadding);
              bounds.xMin -= padding;
              bounds.xMax += padding;
              bounds.yMin -= padding;
              bounds.yMax += padding;
          }
          if (bounds.Contains(aim))
              hit = true;
      });
      return hit;
  }
  static Color Rgb(int c)=>new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
  private RoomRuntime suspendedMapRoom;
  private string sequelMapPrefix;
  private static readonly string[] SequelMapFloors = { "Basement", "Floor1", "Floor2" };
  private bool IsMapView => gameRuntime.IsSequel
      ? suspendedMapRoom != null
      : runtime.RoomId == "floor1" || runtime.RoomId == "floor2" || runtime.RoomId == "floor_base";

  private void OpenSequelMap()
  {
      if (suspendedMapRoom != null || runtime.Busy || runtime.Combat.Active ||
          runtime.State.Quantity("invMap") <= 0)
          return;

      string world = runtime.State.Get("lf");
      string floor = runtime.State.Get("varFloor");
      int index = floor == "basement" ? 0 : floor == "floor2" ? 2 : 1;
      sequelMapPrefix = world == "light" ? "lightMap" : "darkMap";
      var source = runtime;
      var map = gameRuntime.CreateRoom(debugRooms, debugScripts, lan,
          message => trace.WriteLine("MAP " + message));
      foreach (var pair in source.State.Variables)
          map.State.Set(pair.Key, pair.Value);
      foreach (var pair in source.State.Inventory)
          map.State.Add(pair.Key, pair.Value);
      foreach (var pair in source.State.Settings)
          map.State.Settings[pair.Key] = (object[])pair.Value.Clone();
      foreach (var pair in source.State.ActionKeys)
          map.State.ActionKeys[pair.Key] = pair.Value;
      map.State.Set("s_screenWidth", 310);
      map.State.Set("s_screenHeight", 270);
      map.Load(sequelMapPrefix + SequelMapFloors[index]);
      suspendedMapRoom = source;
      runtime = map;
      ResetMapPresentation();
  }

  private void ResetMapPresentation()
  {
      focus = target = null;
      inventoryOpen = false;
      entryVisuals = null;
      preparingRoom = true;
      dissolveRemaining = 0;
      menuRoom = runtime.RoomId;
  }

  private void CloseSequelMap()
  {
      if (suspendedMapRoom == null)
          return;
      runtime.Scheduler.Cancel();
      runtime = suspendedMapRoom;
      suspendedMapRoom = null;
      sequelMapPrefix = null;
      ResetMapPresentation();
      preparingRoom = false;
      ready = true;
  }

  private void DrawSequelMapControls()
  {
      bool enabled = GUI.enabled;
      GUI.enabled = enabled;
      if (BackIconButton(new Rect(4, 4, 26, 26)))
      {
          CloseSequelMap();
          return;
      }
      string[] labels = { T("Basement"), T("Floor 1"), T("Floor 2") };
      for (int i = 0; i < SequelMapFloors.Length; i++)
      {
          string id = sequelMapPrefix + SequelMapFloors[i];
          GUI.enabled = enabled && !runtime.Busy && runtime.Error == null && runtime.RoomId != id;
          if (ActionButton(new Rect(4 + i * 84, 230, 80, 22), new GUIContent(labels[i]), ""))
          {
              audioPlayer?.UIHook("ui.map", "ui.select");
              runtime.Load(id);
              ResetMapPresentation();
              break;
          }
      }
      GUI.enabled = enabled;
  }
  private string hoveredButton;
  private string currentHoveredButton;

  private RoomRuntime audioRuntime;
  private ScriptUIRequest audioRequest;
  private long audioNotice = -1;

  private void PresentLocalization(ScriptUIRequest request)
  {
      if (Event.current.type != EventType.Repaint)
          return;
      if (audioRuntime == runtime && audioRequest == request)
          return;
      audioRuntime = runtime;
      audioRequest = request;
      audioNotice = -1;
      bool document = IsDocumentPage(request);
      if (audioPresentationKind != (document ? "doc" : request.Opcode == 55 ? "cutscene" : "dialogue"))
      {
          if (audioPresentationKind != null) audioPlayer.UIHook(audioPresentationKind + ".close");
          audioPresentationKind = document ? "doc" : request.Opcode == 55 ? "cutscene" : "dialogue";
          audioPlayer.UIHook(audioPresentationKind + ".open");
      }
      audioPlayer.LocalizationAudio(lan.Language, request.LocalizationIndex, document);
  }

  private void PresentNoticeLocalization()
  {
      if (Event.current.type != EventType.Repaint)
          return;
      if (audioRuntime == runtime && audioNotice == runtime.NoticeSequence)
          return;
      audioRuntime = runtime;
      audioRequest = null;
      audioNotice = runtime.NoticeSequence;
      audioPlayer.LocalizationAudio(lan.Language, runtime.NoticeLocalizationIndex);
  }

  private void LateUpdate()
  {
      if (runtime == null || audioPlayer == null)
          return;
      audioPlayer.World(startMenu ? "menu" : WorldKey());
      ObserveLegacyAudio();
      if (audioRuntime != runtime || (audioRequest != null && audioRequest != runtime.Scheduler.Host.PendingUI)
          || (audioNotice >= 0 && (runtime.Notice == null || runtime.Scheduler.Now >= runtime.NoticeUntil || runtime.Scheduler.Host.PendingUI != null)))
      {
          audioPlayer.StopVoice();
          audioRequest = null;
          audioNotice = -1;
          audioRuntime = runtime;
      }
  }

  void OnGUI()
        {
            if (!PCGamepadInput.BeginGUI()) return;
            try { DrawInputGUI(); } finally { PCGamepadInput.EndGUI(); }
        }

        private void DrawInputGUI()
  {
      bool repaint = Event.current.type == EventType.Repaint;
      if (repaint)
      {
          currentHoveredButton = null;
          BeginKeyboardMenuDraw();
      }

      DrawInterface();
      if (repaint) EndKeyboardMenuDraw();

      if (repaint)
      {
          if (currentHoveredButton != null && currentHoveredButton != hoveredButton)
              audioPlayer?.UIHook("ui.hover");

          hoveredButton = currentHoveredButton;
      }
  }

  private void TrackButton(Rect rect, GUIContent content)
  {
      TrackAction(rect);
      if (Event.current.type != EventType.Repaint || !Hovered(rect))
          return;

      Vector2 position = GUIUtility.GUIToScreenPoint(rect.position);
      currentHoveredButton = runtime.RoomId + ":" + startMenu + ":" + optionsOpen
          + ":" + pauseOpen + ":" + languageOpen + ":" + audioOptions
          + ":" + inventoryOpen + ":" + position + ":" + content.text + ":" + content.tooltip;
  }

  private void ButtonSound(bool clicked, GUIContent content, string hook)
  {
      if (!clicked || hook == "")
          return;

      if (hook == null)
          hook = SemanticButtonHook(content.text) ?? (content.text == T("Back") || content.text == T("Cancel")
              || content.text == T("Resume") ? "ui.back" : "ui.select");

      if (hook == "ui.select") audioPlayer?.UIHook(hook);
      else audioPlayer?.UIHook(hook, "ui.select");
  }

  void DrawInterface(){if(runtime==null)return;var req=runtime.Scheduler.Host.PendingUI;bool narrative=req!=null&&req.Opcode==55;bool showBorders=!startMenu&&!debugMenu&&!pauseOpen&&!optionsOpen&&(sideHud!=null||gameRuntime.IsSequel);bool showHud=showBorders&&!narrative&&(gameRuntime.IsSequel?!FullSequelScene:runtime.RoomId!="2e");float canvasWidth=256f;float canvasHeight=256f;float scale=DisplayScale;var old=GUI.matrix;if(startMenu&&!optionsOpen&&!languageOpen){PCGamepadInput.RequestSystemCursor(true);cursorOverAction=false;DrawTitleScreen();GUI.matrix=old;return;}GUI.matrix=Matrix4x4.TRS(new Vector3((Screen.width-canvasWidth*scale)/2,(Screen.height-canvasHeight*scale)/2,0),Quaternion.identity,new Vector3(scale,scale,1));if(showBorders)DrawHudBackground(scale);GUI.BeginGroup(new Rect(0,0,canvasWidth,canvasHeight));cursorOverAction=false;if(languageOpen){PCGamepadInput.RequestSystemCursor(true);DrawLanguageMenu();GUI.EndGroup();GUI.matrix=old;return;}if(optionsOpen||pauseOpen){PCGamepadInput.RequestSystemCursor(true);if(optionsOpen)DrawOptions();else DrawPause();GUI.EndGroup();GUI.matrix=old;return;}if(debugMenu){PCGamepadInput.RequestSystemCursor(true);DrawDebugMenu();GUI.EndGroup();GUI.matrix=old;return;}var col=GUI.color;GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,canvasWidth,canvasHeight),white);GUI.color=col;if(runtime.PresentationReady||!preparingRoom){DrawViewportObjects();}DrawSolvedSafeCloseup();if(req==null&&!inventoryOpen&&!preparingRoom&&!IsMapView&&(runtime.Combat.Active||runtime.DeathInProgress))CombatDebugOverlay.Draw(gameRuntime.IsSequel?1:0,new Rect(6,6,216,44),runtime.Combat.LastAttackDebug);bool uiEnabled=GUI.enabled;if(dissolveRemaining>0)GUI.enabled=false;if(req!=null&&(req.Opcode==55||!preparingRoom&&dissolveRemaining<=0)){PresentLocalization(req);if(dialogueId!=req.Id){dialogueId=req.Id;dialogueScroll=Vector2.zero;}if(req.Opcode==21){DrawReceived(req);}else if(req.Opcode==55){DrawNarrative(req);DrawDialogueActions(req,new Rect(150,221,90,22),new Rect(8,221,136,22),T("Skip Cutscene"));}else if(req.Opcode==25){if(dialogueSkin.UsesNotebook){dialogueSkin.SymmetricFrame(new Rect(12,60,232,150),runtime.State);var choiceStyle=dialogueSkin.Text(runtime.State,true);choiceStyle.alignment=TextAnchor.MiddleCenter;GUI.Label(new Rect(20,64,216,18),T("Choose"),choiceStyle);}else GUI.Box(new Rect(12,60,232,150),T("Choose"));for(int i=0;i<req.Operands.Length;i++){var a=(object[])req.Operands[i];if(ActionButton(new Rect(20,85+i*25,216,24),lan.Resolve(ScriptValue.Str(a[0]))))runtime.Scheduler.CompleteUI(req.Id,a[1]);}}else{bool document=IsDocumentPage(req);
   var panel=document?new Rect(13,13,230,230):new Rect(8,142,240,106);dialogueSkin.Frame(panel,runtime.State);bool hasSpeaker=!string.IsNullOrEmpty(req.Speaker);var style=dialogueSkin.Text(runtime.State);float inset=dialogueSkin.UsesNotebook?22:16;float left=panel.x+inset;float width=panel.width-inset-16;if(hasSpeaker)GUI.Label(new Rect(left,panel.y+9,width,15),req.Speaker,dialogueSkin.Text(runtime.State,true));float top=panel.y+(hasSpeaker?25:11);float visible=219-top;DrawTextScroll(new Rect(left,top,width,visible),DialogueDisplay(req),style);bool canSkip=runtime.Scheduler.Active!=null&&runtime.Scheduler.Active.Slot==7&&req.Opcode==13&&runtime.Scheduler.Host.CanSkipOpening(runtime.Scheduler.Active,runtime.State);
   DrawDialogueActions(req,new Rect(150,221,90,22),canSkip?(Rect?)new Rect(dialogueSkin.UsesNotebook?30:12,221,dialogueSkin.UsesNotebook?116:132,22):null,T(gameRuntime.IsSequel?"Skip Cutscene":"Skip Tutorial"));}}
   else if(!preparingRoom&&dissolveRemaining<=0&&!runtime.ForegroundBusy&&runtime.Error==null){if(runtime.Combat.PlayerDead){MenuPanel(T("Game Over"));if(ActionButton(new Rect(28,150,200,30),T("Return to title")))ReturnToTitle();}else if(runtime.Combat.Active&&!inventoryOpen){target=null;}else if(IsMapView){DrawMapControls();}else if(DrawPuzzleInput()){}else if(!runtime.Busy)DrawInteraction();else if(target!=null||inventoryOpen){bool enabled=GUI.enabled;GUI.enabled=false;DrawInteraction();GUI.enabled=enabled;}}if(gameRuntime.IsSequel&&runtime.Error!=null){GUI.Box(new Rect(8,8,240,68),"Script execution stopped");GUI.Label(new Rect(16,32,224,40),"Room "+runtime.RoomId+" — F8 for details. See room_trace.txt.");}if(req==null&&runtime.Notice!=null&&runtime.Scheduler.Now<runtime.NoticeUntil){DrawNotice();}GUI.enabled=uiEnabled;if(req==null||req.Opcode!=55)DrawDissolve();
   if (!inventoryOpen && !IsMapView && req == null && dissolveRemaining <= 0) presetNotice.Draw(canvasWidth);
   GUI.EndGroup();if(showHud)DrawSideHud(req!=null,scale);DrawCursor(req!=null,showHud);DrawPointerPositionDebug();GUI.matrix=old;}
  // Gamepad confirmation/skip already run through HandleGameplayKeyboard.
  // Prompts are intentionally not GUI controls in controller mode.
  void DrawDialogueActions(ScriptUIRequest req, Rect continueRect, Rect? skipRect = null, string skipLabel = null)
  {
      if (PCGamepadInput.Active)
      {
          var style = dialogueSkin.Text(runtime.State);
          if (skipRect.HasValue)
          {
              Rect area=skipRect.Value;
              if (req.Opcode!=55 && dialogueSkin.UsesNotebook)
              {
                  float left=IsDocumentPage(req)?42:37;
                  area=Rect.MinMaxRect(left,area.yMin,area.xMax,area.yMax);
              }
              PCGamepadInput.Prompt(area, PadGlyph.East, skipLabel, style);
          }
          PCGamepadInput.Prompt(continueRect, PadGlyph.South, T("Continue"), style);
          return;
      }
      if (skipRect.HasValue && ActionButton(skipRect.Value, skipLabel)) runtime.Scheduler.SkipSequence(req.Id);
      if (ActionButton(continueRect, T("Continue"))) runtime.Scheduler.CompleteUI(req.Id);
  }
  // Narrative is a self-contained presentation, independent of room initialization.
  void DrawNarrative(ScriptUIRequest req){
   var old=GUI.color;GUI.color=Color.white;
   GUI.DrawTexture(new Rect(0,0,256,256),white);
   var style=new GUIStyle(GUI.skin.label){wordWrap=true,alignment=TextAnchor.MiddleCenter};
   style.normal.textColor=style.hover.textColor=style.active.textColor=style.focused.textColor=Color.black;
   ControllerPromptText.Draw(new Rect(12,75,232,106),DialogueDisplay(req),style);GUI.color=old;
  }
  string Resolve(object v)=>lan.Resolve(ScriptValue.Str(v));
  private void RefreshInventoryItems(string preferredItem = null)
  {
      items.Clear();
      foreach (var pair in runtime.State.Inventory.OrderBy(x=>x.Key==runtime.State.Get("s_firstInventoryItem")?0:1).ThenBy(x=>x.Key))
      {
          var id = pair.Key;
          if (id == "invMap" && (sideHud != null || gameRuntime.IsSequel)) continue;
          items.Add(new ItemView { Id=id, Name=Resolve(runtime.Query(id,1,id)),
              Graphic=ScriptValue.Str(runtime.Query(id,4,null)), Quantity=pair.Value,
              Special=ScriptValue.Int(runtime.Query(id,43,0))!=0 });
      }
      int index = preferredItem == null ? 0 : items.FindIndex(item => item.Id == preferredItem);
      selectedItem = Mathf.Max(0,index);
      inventoryPage = selectedItem / 12;
  }
  void OpenInventory()
  {
      if (IsMapView || gameRuntime.IsSequel && runtime.Combat.Active) return;
      RefreshInventoryItems();
      menuRoom = runtime.RoomId;
      inventoryOpen = true;
      audioPlayer?.UIHook("ui.inventory.open", "ui.select");
  }
  void Act(int slot){var o=target;target=null;inventoryOpen=false;runtime.Activate(o,slot);}
  private Rect ClassicSelectorRect(int direction)
  {
      var c = selectorCenter;
      switch (direction)
      {
          case 0: return new Rect(c.x - 11, c.y - 30, 22, 20); // Eye
          case 1: return new Rect(c.x + 10, c.y - 10, 22, 20); // Hand
          case 2: return new Rect(c.x - 11, c.y + 10, 22, 20); // Mouth
          default: return new Rect(c.x - 31, c.y - 10, 22, 20); // Item
      }
  }

  private bool FocusControllerSelector()
  {
      if (!PCGamepadInput.Active) return false;
      Rect up, right, left;
      Rect? down = null;
      if (UseBorrowedSelector)
      {
          BorrowedSelectorLayout(out _, out Rect[] hits, out _);
          left = hits[0]; up = hits[1]; right = hits[2];
          if (hits.Length == 4) down = hits[3];
      }
      else if (gameRuntime.IsSequel && HasSequelOmsArt && sequelOmsHitRects != null)
      {
          up = SequelOmsAt(selectorCenter, sequelOmsHitRects[0]);
          left = SequelOmsAt(selectorCenter, sequelOmsHitRects[1]);
          right = SequelOmsAt(selectorCenter, sequelOmsHitRects[2]);
      }
      else
      {
          up = ClassicSelectorRect(0); right = ClassicSelectorRect(1); left = ClassicSelectorRect(3);
          if (!gameRuntime.IsSequel) down = ClassicSelectorRect(2);
      }
      PCGamepadInput.FocusInteraction(up, right, down, left);
      Vector2 pos = PCGamepadInput.Position;
      return up.Contains(pos) || right.Contains(pos) || left.Contains(pos) ||
          (down.HasValue && down.Value.Contains(pos));
  }

  void DrawInteraction(){
   if(inventoryOpen){DrawInventory();return;}
   if(target!=null){var ev=Event.current;bool controllerOverSelector=FocusControllerSelector();if((PCGamepadInput.Type(ev)==EventType.MouseDown&&PCGamepadInput.ButtonIndex(ev)==1)||(Vector2.Distance(PCGamepadInput.Position,clickOrigin)>92&&!BorrowedSelectorNear(PCGamepadInput.Position)&&!controllerOverSelector)){target=null;if(PCGamepadInput.Type(ev)==EventType.MouseDown)PCGamepadInput.Use(ev);return;}int hand=gameRuntime.IsSequel?new[]{15,10,13,11,12}.FirstOrDefault(x=>runtime.HasSlot(target,x)):new[]{15,10,13,11,12}.LastOrDefault(x=>runtime.HasSlot(target,x));bool canAct=GUI.enabled&&!runtime.Busy;var c=selectorCenter;bool eye=runtime.HasSlot(target,9),mouth=runtime.HasSlot(target,17);bool graphic=!gameRuntime.IsSequel&&images.ContainsKey("OMS_menu")&&images.ContainsKey("OMS_symbols");
   if (DrawBorrowedSelector(canAct, eye, hand, mouth)) return;
   if (!string.IsNullOrEmpty(targetName))
   {
       float nameWidth = Mathf.Min(160, 2 * Mathf.Min(c.x, 256 - c.x));
       var labelRect = new Rect(c.x - nameWidth / 2, Mathf.Max(1, c.y - 64), nameWidth, 32);
       InteractionNameLabel.Draw(labelRect, targetName);
   }
   if (gameRuntime.IsSequel && DrawSequelOmsSelector(c, canAct, eye, hand)) return;
   if(graphic)GUI.DrawTexture(new Rect(c.x-31,c.y-30,63,61),InterfacePalette.TextureFor(images["OMS_menu"]));
   if(SelectorButton(ClassicSelectorRect(0),canAct&&eye,graphic,"( o )")){Act(9);return;}
   if(SelectorButton(ClassicSelectorRect(1),canAct&&hand!=0,graphic,"H")){Act(hand);return;}
   if(!gameRuntime.IsSequel&&SelectorButton(ClassicSelectorRect(2),canAct&&mouth,graphic,":-P")){Act(17);return;}
   if(SelectorButton(ClassicSelectorRect(3),canAct&&!IsMapView&&runtime.State.Inventory.Count>0,graphic,"[ ]", "")){OpenInventory();return;}
   if(graphic)GUI.DrawTexture(new Rect(c.x-25,c.y-22,51,45),InterfacePalette.TextureFor(images["OMS_symbols"]));return;}
   if(!gameRuntime.IsSequel&&sideHud==null&&!IsMapView&&(gameRuntime.IsSequel||ScriptValue.Int(runtime.State.Get("m9"))==0)&&HudIconButton(new Rect(176,224,78,30),"kb",BindingHint("Inventory", PCAction.Inventory))){OpenInventory();return;}
   var pos=PCGamepadInput.Position;if(!InsideRoom(pos))return;var hit=FindHitObject(ToRoom(pos));var ev2=Event.current;bool click=PCGamepadInput.Type(ev2)==EventType.MouseDown&&PCGamepadInput.ButtonIndex(ev2)==0;if(click&&gameRuntime.IsSequel&&runtime.RoomId=="puzzleNamePlate")trace?.WriteLine("NAMEPLATE INPUT hit="+(hit?.Definition.Script??"none")+" owners="+string.Join(",",runtime.Objects.Where(o=>Orphan2PuzzleControls.IsNameplateScript(o.Definition.Script)).Select(o=>o.Definition.Script+" active="+o.Active+" eligible="+o.Eligible+" direct="+runtime.HasSlot(o,32))));if(click&&hit!=null&&IsDirectNameplateControl(hit)){PCGamepadInput.Use(ev2);ActivateDirectObject(hit);return;}if(runtime.RoomId!="gatePuzzle"&&focus!=hit&&(PCGamepadInput.Type(ev2)==EventType.MouseMove||click||ev2.type==EventType.Repaint)){if(runtime.ChangeFocus(focus,hit))focus=hit;}
   if(!click||hit==null)return;PCGamepadInput.Use(ev2);if(runtime.HasSlot(hit,32)){if(runtime.RoomId=="gatePuzzle"&&hit.Definition.Index>=9&&hit.Definition.Index<=12)runtime.GateClick(hit);else ActivateDirectObject(hit);return;}target=hit;menuRoom=runtime.RoomId;clickOrigin=pos;selectorCenter=new Vector2(Mathf.Clamp(pos.x,46,210),Mathf.Clamp(pos.y,64,210));targetName=runtime.HasSlot(hit,1)?Resolve(runtime.Query(hit.Definition.Script,1,null,hit)):"";return;
  }
  private void DrawControllerSelectorOutline(Rect r)
  {
      if (!PCGamepadInput.Active || Event.current.type != EventType.Repaint) return;
      Color previous = GUI.color;
      GUI.color = InterfacePalette.Tint(new Color32(219,167,25,255));
      GUI.DrawTexture(new Rect(r.x,r.y,r.width,1),white);
      GUI.DrawTexture(new Rect(r.x,r.yMax-1,r.width,1),white);
      GUI.DrawTexture(new Rect(r.x,r.y,1,r.height),white);
      GUI.DrawTexture(new Rect(r.xMax-1,r.y,1,r.height),white);
      GUI.color = previous;
  }
  bool SelectorButton(Rect r,bool enabled,bool graphic,string fallback, string hook = null){
   if(gameRuntime.IsSequel){
    string key=fallback=="( o )"?"eye":fallback=="H"?"hand":fallback=="[ ]"?"item":null;
    if(key!=null&&sequelInteractionIcons.ContainsKey(key))return DrawSequelInteractionIcon(r,enabled,key,hook);
   }
   bool old=GUI.enabled;GUI.enabled=old&&enabled;if(graphic&&GUI.enabled&&r.Contains(PCGamepadInput.Position)){if(images.TryGetValue("OMS_selected",out var t))GUI.DrawTexture(new Rect(r.center.x-W(t)/2f,r.center.y-H(t)/2f,W(t),H(t)),t);else DrawControllerSelectorOutline(r);}bool clicked=graphic?ActionButton(r,GUIContent.none,GUIStyle.none,hook):ActionButton(r,new GUIContent(fallback),hook);GUI.enabled=old;return clicked;}
  void TrackAction(Rect r){if(GUI.enabled&&r.Contains(PCGamepadInput.Position))cursorOverAction=true;}
  bool Hovered(Rect r)=>GUI.enabled&&r.Contains(PCGamepadInput.Position);
  bool ActionButton(Rect r,string label)=>ActionButton(r,new GUIContent(label));
  bool ActionButton(Rect r,GUIContent label, string hook = null){
   TrackButton(r, label);
   bool keyboardClicked = KeyboardMenuButton(out bool keyboardFocused);
   dialogueSkin.SymmetricFrame(r,runtime.State,Hovered(r) || keyboardFocused);
   bool clicked=PCGamepadInput.Button(r,GUIContent.none,GUIStyle.none) || keyboardClicked;
   var old=GUI.color;if(!GUI.enabled)GUI.color=new Color(old.r,old.g,old.b,old.a*0.4f);
   if(label.image!=null){float k=Mathf.Min(1,Mathf.Min((r.width-8)/W(label.image),(r.height-6)/H(label.image)));Texture artwork=label.image;
       if (artwork is Texture2D arrow && (images.TryGetValue("inv_arrowLeft", out var leftArrow) && arrow == leftArrow || images.TryGetValue("inv_arrowRight", out var rightArrow) && arrow == rightArrow))
           artwork=InterfacePalette.TextureFor(arrow);
       GUI.DrawTexture(new Rect(r.center.x-W(label.image)*k/2,r.center.y-H(label.image)*k/2,W(label.image)*k,H(label.image)*k),artwork);}
   else{var style=dialogueSkin.Text(runtime.State);style.fontSize=10;style.alignment=TextAnchor.MiddleCenter;style.wordWrap=true;while(style.fontSize>6&&style.CalcHeight(label,r.width-4)>r.height-2)style.fontSize--;GUI.Label(r,label,style);}
   GUI.color=old;
   ButtonSound(clicked, label, hook);
   return clicked;
  }

  bool ActionButton(Rect r, GUIContent label, GUIStyle style, string hook = null)
  {
      TrackButton(r, label);
      bool keyboardClicked = KeyboardMenuButton(out _);
      bool clicked = PCGamepadInput.Button(r, label, style) || keyboardClicked;
      ButtonSound(clicked, label, hook);
      return clicked;
  }
  bool IsDocumentReaction(ScriptUIRequest req){
   var c=runtime.Scheduler.Active;
   if(gameRuntime.IsSequel||req==null||c==null||c.Slot!=9||req.Opcode!=13||req.Operands.Length==0)return false;
   string key=ScriptValue.Str(req.Operands[0]);
   return c.Script.Id=="9i"&&key=="$5a"||c.Script.Id=="7n"&&key=="$b4";
  }
  bool IsDocumentPage(ScriptUIRequest req){
   var c=runtime.Scheduler.Active;
   if(examineReturnRoom==null||c==null||c.Slot!=9||req==null||req.Operands.Length==0)return false;
   if(gameRuntime.IsSequel) return IsSequelDocument(c.Script.Id) && (req.Opcode==13||req.Opcode==37) && string.IsNullOrEmpty(req.Speaker);
   string key=ScriptValue.Str(req.Operands[0]);
   return c.Script.Id=="2j"&&key=="$56"||c.Script.Id=="7l"&&key=="$cy"||c.Script.Id=="7n"&&key=="$b3"||c.Script.Id=="9i"&&key=="$59";
  }
  private bool IsSequelPuzzle => gameRuntime.IsSequel && Orphan2PuzzleControls.IsPuzzle(runtime);

  private void HandleSequelMouseReload()
  {
      if (FullSequelScene || target != null || inventoryOpen || preparingRoom ||
          languageOpen || runtime.Error != null || runtime.Combat.PlayerDead ||
          runtime.Scheduler.Host.PendingUI != null || runtime.State.Quantity("invGun") <= 0)
          return;

      // R also works while holstered. Right-click stays a normal interaction
      // gesture when the weapon is holstered. Attack waits may queue a reload.
      if (runtime.Combat.Equipped && PCGamepadInput.MouseDown(1))
          runtime.Combat.RequestReload();
  }

  string PuzzleExitScript(){switch(runtime.RoomId){
   case "clockPuzzle":case "clockPuzzle2":case "clockPuzzle3":case "safePuzzle":case "children_drawing":return "2m";
   case "blackboardPuzzle":return "ak";
   case "gatePuzzle":return "fw";
   default:return null;
  }}
  bool BackIconButton(Rect r){
   // Graphics IDs are title-local: SH2 h4 is not the SH1 close icon.
   var closeIcons = gameRuntime.IsSequel ? temporaryHudIcons : images;
   if (!closeIcons.TryGetValue("h4", out var icon))
       return ActionButton(r, new GUIContent("X", T("Back")), "ui.back");
   bool clicked=ActionButton(r,new GUIContent("",T("Back")),"ui.back");
   var old=GUI.color;if(!GUI.enabled)GUI.color=new Color(old.r,old.g,old.b,old.a*0.4f);
   float k=Mathf.Min(1,Mathf.Min((r.width-4)/W(icon),(r.height-4)/H(icon)));
   GUI.DrawTexture(new Rect(r.center.x-W(icon)*k/2,r.center.y-H(icon)*k/2,W(icon)*k,H(icon)*k),icon);
   GUI.color=old;return clicked;
  }
  private RoomObjectState FindPuzzleExitObject(){
   RoomObjectState exit;
   if (gameRuntime.IsSequel)
   {
       if (!IsSequelPuzzle) return null;
       if (sequelPuzzleExit == null || !runtime.Objects.Contains(sequelPuzzleExit) ||
           !sequelPuzzleExit.Active || !sequelPuzzleExit.Eligible)
           sequelPuzzleExit = Orphan2PuzzleControls.FindExit(runtime, SceneWidth, SceneHeight);
       exit = sequelPuzzleExit;
       if (exit == null)
       {
           // Do not hide the original exit if a mod changes its topology.
           if (missingPuzzleExitRoom != runtime.RoomId)
           {
               missingPuzzleExitRoom = runtime.RoomId;
               trace?.WriteLine("SH2 PUZZLE EXIT not identified: " + runtime.RoomId);
           }
           return null;
       }
   }
   else
   {
       string script = PuzzleExitScript();
       if (script == null) return null;
       exit = runtime.Objects.FirstOrDefault(o => o.Definition.Script == script && runtime.HasSlot(o,32));
   }
   return exit;
  }
  bool DrawPuzzleExit(){
   if (inventoryOpen || target != null) return false;
   var exit = FindPuzzleExitObject();
   bool drawingCloseup = gameRuntime.IsSequel && runtime.RoomId == "lightWaitingRoomDrawing" && runtime.History.Count > 0;
   if (exit == null && !drawingCloseup && (gameRuntime.IsSequel || PuzzleExitScript() == null)) return false;
   var rect=new Rect(4,4,26,26);bool enabled=GUI.enabled;
   GUI.enabled=enabled&&!runtime.Busy&&(exit!=null&&exit.Active&&exit.Eligible || exit==null&&drawingCloseup);
   bool clicked=BackIconButton(rect);GUI.enabled=enabled;
   if(clicked){ActivatePuzzleExit(exit);return true;}
   // Reserve the button area even on MouseDown, so puzzle hotspots cannot receive the click.
   return rect.Contains(PCGamepadInput.Position);
  }
  void DrawNotice(){PresentNoticeLocalization();dialogueSkin.Frame(new Rect(64,64,128,128),runtime.State);var style=dialogueSkin.Text(runtime.State);style.alignment=TextAnchor.MiddleCenter;ControllerPromptText.Draw(new Rect(dialogueSkin.UsesNotebook?86:76,82,dialogueSkin.UsesNotebook?94:104,92),lan.ResolveDisplay(runtime.NoticeLocalizationIndex,ControllerPromptText.Format)??runtime.Notice,style);}
  private string DialogueDisplay(ScriptUIRequest req)
      => lan.ResolveDisplay(req.LocalizationIndex,ControllerPromptText.Format)??req.Text;
  void DrawTextScroll(Rect r,string text,GUIStyle style){
   text=(text??"").Replace("\\n","\n");float width=r.width;float height=ControllerPromptText.Height(text,width,style);bool scroll=height>r.height;if(scroll){width-=18;height=ControllerPromptText.Height(text,width,style);}float max=Mathf.Max(0,height-r.height);var ev=Event.current;
   if(scroll&&PCGamepadInput.Type(ev)==EventType.ScrollWheel&&r.Contains(PCGamepadInput.Position)){dialogueScroll.y+=ev.delta.y*12;PCGamepadInput.Use(ev);}
   if(scroll){float x=r.xMax-16;var up=new Rect(x,r.y,16,16);var down=new Rect(x,r.yMax-16,16,16);if(ActionButton(up,"▲"))dialogueScroll.y-=24;if(ActionButton(down,"▼"))dialogueScroll.y+=24;var track=new Rect(x,r.y+17,16,Mathf.Max(1,r.height-34));dialogueSkin.SymmetricFrame(track,runtime.State);float thumbHeight=Mathf.Min(track.height,Mathf.Max(12,track.height*r.height/height));float travel=track.height-thumbHeight;dialogueScroll.y=Mathf.Clamp(dialogueScroll.y,0,max);var thumb=new Rect(x,track.y+travel*dialogueScroll.y/max,16,thumbHeight);int id=GUIUtility.GetControlID(48129,FocusType.Passive,track);if(PCGamepadInput.Type(ev)==EventType.MouseDown&&PCGamepadInput.ButtonIndex(ev)==0&&track.Contains(PCGamepadInput.Position)){GUIUtility.hotControl=id;PCGamepadInput.Use(ev);dialogueScroll.y=travel>0?max*Mathf.Clamp01((PCGamepadInput.Position.y-track.y-thumbHeight/2)/travel):0;}else if(PCGamepadInput.Type(ev)==EventType.MouseDrag&&GUIUtility.hotControl==id){dialogueScroll.y=travel>0?max*Mathf.Clamp01((PCGamepadInput.Position.y-track.y-thumbHeight/2)/travel):0;PCGamepadInput.Use(ev);}else if(PCGamepadInput.Type(ev)==EventType.MouseUp&&GUIUtility.hotControl==id){GUIUtility.hotControl=0;PCGamepadInput.Use(ev);}dialogueSkin.SymmetricFrame(thumb,runtime.State,Hovered(thumb)||GUIUtility.hotControl==id);TrackAction(track);}
   dialogueScroll.y=Mathf.Clamp(dialogueScroll.y,0,max);GUI.BeginGroup(new Rect(r.x,r.y,width,r.height));ControllerPromptText.Draw(new Rect(0,-dialogueScroll.y,width,Mathf.Max(height,r.height)),text,style);GUI.EndGroup();
  }
  void DrawReceived(ScriptUIRequest req){
   var panel=new Rect(64,64,128,128);dialogueSkin.Frame(panel,runtime.State);
   if(req.ItemGraphic!=null&&images.TryGetValue(req.ItemGraphic,out var icon)){
    float k=Mathf.Min(1,Mathf.Min(80f/W(icon),48f/H(icon)));
    GUI.DrawTexture(new Rect(128-W(icon)*k/2,100-H(icon)*k/2,W(icon)*k,H(icon)*k),icon);
   }
   var style=dialogueSkin.Text(runtime.State);style.alignment=TextAnchor.MiddleCenter;
   float textLeft=dialogueSkin.UsesNotebook?86:74;float textWidth=dialogueSkin.UsesNotebook?96:108;
   ControllerPromptText.Draw(req.ItemGraphic==null?new Rect(textLeft,78,textWidth,82):new Rect(textLeft,126,textWidth,34),DialogueDisplay(req),style);
   DrawDialogueActions(req,new Rect(88,164,80,20));
  }
  // Mouse and keyboard use the same accepted navigation action. In-place
  // corridor turns do not necessarily request a room transition.
  private void ActivateDirectObject(RoomObjectState action)
  {
      if (action == null || !action.Active || !action.Eligible) return;
      string direction = runtime.Busy ? null : NavigationCursor(action);
      if (!IsMapView && !IsSequelPuzzle && PuzzleExitScript() == null && direction != null)
      {
          string hook = direction.StartsWith("cursorTurn", StringComparison.Ordinal) ? "nav.turn" : "nav.auto";
          string specific = direction.StartsWith("cursorUpStairs", StringComparison.Ordinal) ? "nav.stairs.up" :
              direction.StartsWith("cursorDownStairs", StringComparison.Ordinal) ? "nav.stairs.down" :
              direction == "cursorTurnLeft" ? "nav.turn.left" : direction == "cursorTurnRight" ? "nav.turn.right" :
              direction == "cursorForward" ? "nav.step.forward" : direction == "cursorBack" ? "nav.step.back" : null;
          runtime.Sound(hook + "." + runtime.RoomId + "." + action.Definition.Script, specific, hook);
      }
      runtime.QueueActivation(action, 32);
  }
  string NavigationCursor(RoomObjectState o){if(o==null||!runtime.HasSlot(o,30)||!runtime.HasSlot(o,32))return null;
   if(gameRuntime.IsSequel)
   {
       string direction = ScriptValue.Str(runtime.Query(o.Definition.Script,30,null,o));
       string cursor = PCKeyboardRules.SequelNavigationCursor(direction);
       if (!string.IsNullOrEmpty(direction))
           ReportSequelNavigationTag(o, direction, cursor);
       return cursor;
   }
   switch(o.Definition.Script){
   case "2m":case "3h":case "3j":case "3n":case "3z":case "46":case "4d":case "4g":case "4i":case "4n":case "4q":case "52":case "55":case "57":case "59":case "5a":case "5d":case "5f":case "5j":case "5m":case "5q":case "67":case "6i":case "6k":case "6l":case "6t":case "6x":case "79":case "7b":case "7d":case "7e":case "7h":case "7p":case "7t":case "7w":case "84":case "87":case "88":case "8f":case "8g":case "8j":case "8k":case "8n":case "8q":case "8r":case "9a":case "9t":case "ab":case "aj":case "ak":case "b8":case "c1":case "et":case "ft":case "fv":case "fw":return "cursorBack";
   case "3k":case "4e":case "4j":case "8h":case "8l":case "8s":return "cursorForwardLeft";
   case "3l":case "44":case "4f":case "4k":case "4o":case "4p":case "56":case "58":case "5c":case "5h":case "7a":case "7c":case "7g":case "7r":case "85":case "86":case "89":case "8i":case "8m":case "8o":case "8x":return "cursorForward";
   case "5b":case "5g":case "5n":case "7f":case "7q":case "7x":case "80":return "cursorForwardRight";
   default:return null;}}
  void DrawCursor(bool dialogue,bool showHud){var pos=PCGamepadInput.Position;bool inside=showHud||InsideRoom(pos);
   bool roomAction=(!gameRuntime.IsSequel||InsideRoom(pos))&&!dialogue&&!inventoryOpen&&target==null&&!runtime.Busy&&runtime.Error==null&&runtime.Objects.Any(o=>Hit(o,ToRoom(pos)));
   if(!dialogue&&!inventoryOpen&&target==null&&!runtime.Busy&&runtime.RoomId=="gatePuzzle"&&ScriptValue.Int(runtime.State.Get("ok"))!=0){for(int i=0;i<4;i++){var d=runtime.Objects[i+5].Definition;if(new Rect(d.X,d.Y,d.A+1,d.B+1).Contains(pos))roomAction=true;}}
   string id=inventoryOpen||dissolveRemaining<=0&&(cursorOverAction||roomAction)?"cursorPoint":"cursorIdle";
   if(roomAction&&!cursorOverAction&&dissolveRemaining<=0&&!IsMapView){var nav=NavigationCursor(FindHitObject(ToRoom(pos)));if (gameRuntime.IsSequel) nav = AvailableSequelNavigationArt(nav);if(nav!=null&&images.ContainsKey(nav))id=nav;}
   if(runtime.Combat.Active&&runtime.Combat.Equipped&&!runtime.Combat.PlayerDead&&!dialogue&&!inventoryOpen&&!runtime.ForegroundBusy&&InsideRoom(pos)){id = "haircross";
   if (runtime.Combat is Orphan2CombatRuntime sequelCombat)
   {
       string original = sequelCombat.WeaponCursorGraphic;
       if (images.ContainsKey(original)) id = original;
       else if (sequelCombat.UsesPipe && images.ContainsKey("cs")) id = "cs";
   }
   pos=ToDisplay(new Vector2(runtime.Combat.AimX,runtime.Combat.AimY));
   if (runtime.Combat is Orphan2CombatRuntime recoilCombat)
       pos.y += (float)recoilCombat.RecoilOffsetY * RoomScale;
   else if (runtime.Combat is Orphan1CombatRuntime originalCombat && originalCombat.Enhanced.Alive)
       pos.y += (float)originalCombat.Enhanced.RecoilOffsetY(originalCombat.PresentationTime(runtime.Scheduler.Now)) * RoomScale;
   }
   if (TryDrawBlackboardChalkCursor(pos, dialogue)) return;
   if (TryDrawCrayonCursor(pos, dialogue)) return;
   if(!inside||!ready||!images.TryGetValue(id,out var t)){PCGamepadInput.RequestSystemCursor(true);return;}PCGamepadInput.RequestSystemCursor(false);pos+=CursorOffset(id);var tint=GUI.color;if((id=="haircross"||gameRuntime.IsSequel&&id=="cs")&&runtime.Combat.Focused)GUI.color=Color.red;GUI.DrawTexture(new Rect(pos.x-W(t)/2f,pos.y-H(t)/2f,W(t),H(t)),t);GUI.color=tint;}
  private Texture2D LoadSequelBorder(string root, string name)
  {
      foreach (string folder in new[] { "gfx", "gfx/transform0" })
      {
          string relative = "sh2/" + folder + "/" + name + ".png";
          foreach (string path in ResourceResolver.Candidates(root, relative))
          {
              if (!File.Exists(path) || (!replacementGraphics && path != Path.Combine(root, relative))) continue;
              Texture2D source = new Texture2D(2, 2, TextureFormat.RGBA32, false);
              try
              {
                  if (!source.LoadImage(File.ReadAllBytes(path))) continue;
                  var result = new Texture2D(source.height, source.width, TextureFormat.RGBA32, false);
                  Color32[] pixels = source.GetPixels32(), rotated = new Color32[pixels.Length];
                  for (int y = 0; y < source.height; y++)
                      for (int x = 0; x < source.width; x++)
                      {
                          // Same 90-degree rotation: original top/bottom interior
                          // edges face the room from their respective wings.
                          int dx = source.height - 1 - y;
                          int dy = x;
                          rotated[dy * source.height + dx] = pixels[y * source.width + x];
                      }
                  result.SetPixels32(rotated); result.Apply();
                  result.filterMode = FilterMode.Point; result.wrapMode = TextureWrapMode.Clamp;
                  return result;
              }
              catch (Exception ex) { Debug.LogWarning("SH2 border " + name + ": " + ex.Message); }
              finally { Destroy(source); }
          }
      }
      return null;
  }
  void LoadSideHud(string root){
   if(gameRuntime.IsSequel)
   {
       sequelLeftHud = LoadSequelBorder(root, "border_top");
       sequelRightHud = LoadSequelBorder(root, "border_bottom");
   }
   foreach(var path in new[]{Path.Combine(root,"gfx","bigScreenHUD_hor.png"),Path.Combine(root,gameRuntime.ResourceFolder,"gfx","bigScreenHUD_hor.png"),Path.Combine(root,gameRuntime.ResourceFolder,"gfx","transform0","bigScreenHUD_hor.png"),Path.Combine(root,gameRuntime.IsSequel?"sh":gameRuntime.ResourceFolder,"gfx","bigScreenHUD_hor.png"),Path.Combine(root,gameRuntime.IsSequel?"sh":gameRuntime.ResourceFolder,"gfx","transform0","bigScreenHUD_hor.png")}){
    if(!File.Exists(path))continue;var t=new Texture2D(2,2,TextureFormat.RGBA32,false);if(!t.LoadImage(File.ReadAllBytes(path))){Destroy(t);continue;}t.filterMode=FilterMode.Point;t.wrapMode=TextureWrapMode.Clamp;t=Replacement(path,t);int ow=W(t),oh=H(t);var rotated=new Texture2D(t.height,t.width,TextureFormat.RGBA32,false);var src=t.GetPixels32();var dst=new Color32[src.Length];for(int y=0;y<t.height;y++)for(int x=0;x<t.width;x++)dst[x*t.height+(t.height-1-y)]=src[y*t.width+x];rotated.SetPixels32(dst);rotated.Apply();rotated.filterMode=FilterMode.Point;rotated.wrapMode=TextureWrapMode.Clamp;sideHud=rotated;logicalSizes[rotated]=new Vector2Int(oh,ow);Destroy(t);break;
   }
  }
  void DrawHudBackground(float scale){
   float wing=HudWing(scale);
   if (gameRuntime.IsSequel && sequelLeftHud != null)
       GUI.DrawTexture(new Rect(-wing,0,wing,256),InterfacePalette.TextureFor(sequelLeftHud),ScaleMode.StretchToFill);
   else if (sideHud != null)
       GUI.DrawTextureWithTexCoords(new Rect(-wing,0,wing,256),InterfacePalette.TextureFor(sideHud),new Rect(1,0,-1,1));
   if (gameRuntime.IsSequel && sequelRightHud != null)
       GUI.DrawTexture(new Rect(256,0,wing,256),InterfacePalette.TextureFor(sequelRightHud),ScaleMode.StretchToFill);
   else if (sideHud != null)
       GUI.DrawTexture(new Rect(256,0,wing,256),InterfacePalette.TextureFor(sideHud),ScaleMode.StretchToFill);
  }
  private void LoadTemporaryHudIcons(string root)
  {
      foreach (string id in new[] { "kb", "h0", "h1", "lp", "HUD_bullet", "h4" })
      {
          string path = Path.Combine(root, "sh", "gfx", "transform0", id + ".png");
          if (!File.Exists(path)) continue;
          var texture = new Texture2D(2, 2, TextureFormat.RGBA32, false);
          if (!texture.LoadImage(File.ReadAllBytes(path)))
          {
              Destroy(texture);
              continue;
          }
          texture.filterMode = FilterMode.Point;
          texture.wrapMode = TextureWrapMode.Clamp;
          temporaryHudIcons[id] = Replacement(path, texture);
      }
  }
  private bool TryHudIcon(string id, out Texture2D texture)
  {
      return temporaryHudIcons.TryGetValue(id, out texture) || images.TryGetValue(id, out texture);
  }
  bool HudIconButton(Rect r,string graphic,string fallback){
   dialogueSkin.SymmetricFrame(r,runtime.State,Hovered(r));
   bool clicked=ActionButton(r, new GUIContent("", fallback), GUIStyle.none,
       (graphic == "gz" || gameRuntime.IsSequel && graphic == "co") ? "ui.map" : (graphic == "h0" || graphic == "kb") ? "" : null);
   var old=GUI.color;if(!GUI.enabled)GUI.color=new Color(old.r,old.g,old.b,old.a*0.4f);
   if(graphic!=null&&TryHudIcon(graphic,out var icon)){
    float k=Mathf.Min(1,Mathf.Min(Mathf.Max(1,r.width-12)/W(icon),Mathf.Max(1,r.height-12)/H(icon)));
    GUI.DrawTexture(new Rect(r.center.x-W(icon)*k/2,r.center.y-H(icon)*k/2,W(icon)*k,H(icon)*k),graphic == "kb" ? InterfacePalette.TextureFor(icon) : icon);
   }else{var style=dialogueSkin.Text(runtime.State);style.alignment=TextAnchor.MiddleCenter;style.fontSize=9;style.wordWrap=true;while(style.fontSize>6&&style.CalcHeight(new GUIContent(fallback),r.width-4)>r.height-2)style.fontSize--;GUI.Label(r,fallback,style);}
   GUI.color=old;return clicked;
  }
  void DrawTimerBar(Rect r,float fraction){
   fraction=Mathf.Clamp01(fraction);var old=GUI.color;
   GUI.color=InterfacePalette.Tint(new Color32(150,140,112,255));GUI.DrawTexture(r,white);
   var inner=new Rect(r.x+1,r.y+1,r.width-2,r.height-2);
   GUI.color=InterfacePalette.Tint(new Color32(234,226,178,255));GUI.DrawTexture(inner,white);
   int fill=Mathf.RoundToInt(inner.width*fraction);GUI.color=Color.white;
   if(TryHudIcon("lp",out var segment)){for(int i=0;i<fill;i++)GUI.DrawTexture(new Rect(inner.x+i,inner.y,1,inner.height),segment);}
   else{GUI.color=Color.black;GUI.DrawTexture(new Rect(inner.x,inner.y,fill,inner.height),white);}
   GUI.color=old;
  }
  void DrawPlayerStatus(float wing, bool usable, bool allowSequelReload){
   if(!ready||runtime.Error!=null)return;
   var state=runtime.State;
   int maxHealth=ScriptValue.Int(state.Get(gameRuntime.IsSequel?"lc":"m2"));if(maxHealth<=0)return;
   int health=Mathf.Clamp(ScriptValue.Int(state.Get("sys_health")),0,maxHealth);
   float x=-(wing+58)/2;
   var style=dialogueSkin.Text(state);style.alignment=TextAnchor.MiddleCenter;style.fontSize=9;
   dialogueSkin.SymmetricFrame(new Rect(x,12,58,48),state);
   GUI.Label(new Rect(x+4,21,50,12),Resolve(state.Get(gameRuntime.IsSequel?"lg":"m5")),style);
   
   var old=GUI.color;
   DrawTimerBar(new Rect(x+7,41,44,9),health/(float)maxHealth);
   if(state.Quantity("invGun")<=0)return;
   int capacity=Mathf.Max(0,ScriptValue.Int(state.Get(gameRuntime.IsSequel?"le":"m3")));
   int loaded=Mathf.Clamp(ScriptValue.Int(state.Get("sys_ammo")),0,capacity);
   int reserve=state.Quantity(gameRuntime.IsSequel?"invAmmo":"invBulletClips");
   dialogueSkin.SymmetricFrame(new Rect(x,116,58,82),state);
   
   if(TryHudIcon("HUD_bullet",out var bullet)&&capacity<=10){
    for(int i=0;i<capacity;i++){GUI.color=i<loaded?Color.white:new Color(1,1,1,0.18f);GUI.DrawTexture(new Rect(x+9+(i%2)*22,125+(i/2)*10,18,9),bullet);}
    GUI.color=old;
   }
   else GUI.Label(new Rect(x+4,136,50,30),string.Format(T("{0} rounds"),loaded),style);
   bool enabled = GUI.enabled;
   GUI.enabled = (gameRuntime.IsSequel ? allowSequelReload : usable) && runtime.Combat.CanReload;
   string reloadHint = BindingHint("Reload handgun", PCAction.Reload);
   if (ActionButton(new Rect(x,116,58,82), new GUIContent("", reloadHint), GUIStyle.none))
       runtime.Combat.RequestReload();
   GUI.enabled = enabled;
   if (runtime.Combat.Reloading)
   {
       GUI.Label(new Rect(x+4,176,50,10),T("Reloading..."),style);
       DrawTimerBar(new Rect(x+4,187,50,10),runtime.Combat.ReloadProgress);
   }
   else if (runtime.Combat is Orphan2CombatRuntime sequel && sequel.ReloadPending)
       GUI.Label(new Rect(x+4,180,50,12),T("Reloading..."),style);
   else GUI.Label(new Rect(x+4,180,50,12),T("Reserve: ")+reserve,style);
  }
  void DrawCombatHudButtons(Rect gun,Rect aid,bool usable){
   bool pipe = runtime.Combat is Orphan2CombatRuntime sequelCombat && sequelCombat.UsesPipe;
   if (pipe || runtime.State.Quantity("invGun") > 0) {
   GUI.enabled=usable&&runtime.Combat.CanEquip;
   string weaponGraphic = gameRuntime.IsSequel ? (pipe ? "cr" : "cq") : "h1";
   string weaponLabel = T(runtime.Combat.Equipped ? "Holster" : pipe ? "Equip steel pipe" : "Equip gun") + " (" + (PCGamepadInput.Active ? PCGamepadInput.EquipWeapon + " / " + PCGamepadInput.West : PCKeyBindings.Describe(PCAction.EquipOrUse)) + ")";
   if(HudIconButton(gun,weaponGraphic,weaponLabel))runtime.Combat.ToggleWeapon();
   if(runtime.Combat.Equipped){var style=dialogueSkin.Text(runtime.State,true);style.fontSize=8;style.alignment=TextAnchor.LowerCenter;GUI.Label(gun,T("Equipped"),style);}
   }
   int aidCount=runtime.FirstAidCount();
   GUI.enabled=usable&&aidCount>0;
   if(HudIconButton(aid,gameRuntime.IsSequel?"cp":"h0",BindingHint("First aid kit", PCAction.FirstAid))){runtime.UseFirstAid();aidCount=runtime.FirstAidCount();}
   bool aidEnabled=GUI.enabled;GUI.enabled=true;
   var countStyle=dialogueSkin.Text(runtime.State,true);countStyle.fontSize=9;countStyle.alignment=TextAnchor.LowerRight;countStyle.wordWrap=false;
   GUI.Label(new Rect(aid.x+3,aid.y+3,aid.width-7,aid.height-6),aidCount.ToString(),countStyle);
   GUI.enabled=aidEnabled;
  }
  void DrawSideHud(bool dialogue,float scale){
   float wing=HudWing(scale);
   bool enabled=GUI.enabled;GUI.enabled=enabled&&ready&&!dialogue&&!runtime.Busy&&runtime.Error==null&&dissolveRemaining<=0&&!IsMapView&&target==null&&!inventoryOpen&&(gameRuntime.IsSequel||ScriptValue.Int(runtime.State.Get("m9"))==0);
   bool usable=GUI.enabled&&!runtime.Combat.PlayerDead&&!preparingRoom;
   // Reload alone may queue during an enemy attack with no modal dialogue.
   bool allowSequelReload = gameRuntime.IsSequel && enabled && ready && !dialogue &&
       !FullSequelScene && !preparingRoom && dissolveRemaining <= 0 &&
       runtime.Error == null && !runtime.Combat.PlayerDead && target == null && !inventoryOpen;
   DrawPlayerStatus(wing, usable, allowSequelReload);
   const float w=58,h=40;float x=256+(wing-w)/2;
   GUI.enabled=usable&&(!gameRuntime.IsSequel||!runtime.Combat.Active);
   if(HudIconButton(new Rect(x,12,w,h),"kb",BindingHint("Inventory", PCAction.Inventory)))OpenInventory();
   GUI.enabled=usable&&!runtime.Combat.Active&&runtime.State.Quantity("invMap")>0;
   if(HudIconButton(new Rect(x,60,w,h),gameRuntime.IsSequel?"co":"gz",BindingHint("Map", PCAction.Map))){if(gameRuntime.IsSequel)OpenSequelMap();else{runtime.OpenCurrentMap();preparingRoom=IsMapView;}}
   DrawCombatHudButtons(new Rect(-(wing+w)/2,68,w,h),new Rect(x,108,w,h),usable);
   GUI.enabled=enabled&&ready;if(HudIconButton(new Rect(x,156,w,h),null,T("Menu")))pauseOpen=true;
   GUI.enabled=enabled;
  }
  void DrawMapControls(){
   if(gameRuntime.IsSequel){DrawSequelMapControls();return;}
   bool enabled=GUI.enabled;GUI.enabled=enabled&&!runtime.Busy;
   if(BackIconButton(new Rect(4,4,26,26))){runtime.CloseMap();focus=target=null;entryVisuals=null;preparingRoom=true;dissolveRemaining=0;GUI.enabled=enabled;return;}
   string[] ids={"floor_base","floor1","floor2"};string[] labels={T("Basement"),T("Floor 1"),T("Floor 2")};
   for(int i=0;i<3;i++){GUI.enabled=enabled&&!runtime.Busy&&runtime.RoomId!=ids[i];if(ActionButton(new Rect(4+i*84,230,80,22),new GUIContent(labels[i]), "")){
       audioPlayer?.UIHook("ui.map", "ui.select");
       runtime.SwitchMapFloor(ids[i]);focus=target=null;entryVisuals=null;preparingRoom=true;dissolveRemaining=0;break;}}
   GUI.enabled=enabled;
  }
  void DrawDissolve(){if(dissolveRemaining<=0)return;if(gameRuntime.IsSequel){var previous=GUI.color;GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,256,256),white);GUI.color=previous;return;}var old=GUI.color;if(dissolveRemaining>DissolveDuration/2||!images.TryGetValue("dissolveEffectImg",out var tile)){GUI.color=Color.black;GUI.DrawTexture(new Rect(0,0,256,256),white);}else{GUI.color=Color.white;for(int y=0;y<256;y+=H(tile))for(int x=0;x<256;x+=W(tile))GUI.DrawTexture(new Rect(x,y,W(tile),H(tile)),tile);}GUI.color=old;}
  void OnDisable(){PCGamepadInput.RestoreSystemCursor();}
  void OnApplicationFocus(bool focused){if(!focused)PCGamepadInput.RestoreSystemCursor();}
  void DrawInventory(){
   if(dialogueSkin.UsesNotebook) dialogueSkin.SymmetricFrame(new Rect(8,24,240,224),runtime.State);
   else dialogueSkin.Frame(new Rect(8,24,240,224),runtime.State);
   var text=dialogueSkin.Text(runtime.State);GUI.Label(new Rect(20,34,216,18),T("Inventory"),dialogueSkin.Text(runtime.State,true));
   const int pageSize=12;int pages=Mathf.Max(1,(items.Count+pageSize-1)/pageSize);inventoryPage=Mathf.Clamp(inventoryPage,0,pages-1);
   var wheel=Event.current;
   if(GUI.enabled&&pages>1&&PCGamepadInput.Type(wheel)==EventType.ScrollWheel&&new Rect(8,24,240,224).Contains(PCGamepadInput.Position))
   {
       if(wheel.delta.y!=0)MoveInventorySelection(-1,wheel.delta.y>0?1:-1);
       PCGamepadInput.Use(wheel);
   }
   for(int i=0;i<pageSize;i++){int index=inventoryPage*pageSize+i;var r=new Rect(20+(i%4)*54,54+(i/4)*39,50,36);if(index>=items.Count)continue;var item=items[index];
    if(PCGamepadInput.Active && PCGamepadInput.CursorMoved && Event.current.type==EventType.Repaint && r.Contains(PCGamepadInput.Position))selectedItem=index;
    var old=GUI.color;GUI.color=InterfacePalette.Tint(index==selectedItem?new Color32(124,116,98,255):new Color32(210,201,159,255));GUI.DrawTexture(r,white);GUI.color=old;
    if(item.Graphic!=null&&images.TryGetValue(item.Graphic,out var icon)){float k=Mathf.Min(1,Mathf.Min(44f/W(icon),30f/H(icon)));GUI.DrawTexture(new Rect(r.center.x-W(icon)*k/2,r.center.y-H(icon)*k/2,W(icon)*k,H(icon)*k),icon);}else GUI.Label(r,item.Name,text);
    if(item.Quantity>1){var quantityStyle=new GUIStyle(text){alignment=TextAnchor.MiddleRight,padding=new RectOffset(0,0,0,0)};GUI.Label(new Rect(r.x+25,r.y+22,23,14),item.Quantity.ToString(),quantityStyle);}
    if(ActionButton(r,GUIContent.none,GUIStyle.none))selectedItem=index;
   }
   bool enabled=GUI.enabled;if(pages>1){GUI.enabled=enabled&&inventoryPage>0;if(Arrow(new Rect(20,174,30,20),"inv_arrowLeft","<")){inventoryPage--;selectedItem=inventoryPage*pageSize;}GUI.enabled=enabled&&inventoryPage+1<pages;if(Arrow(new Rect(206,174,30,20),"inv_arrowRight",">")){inventoryPage++;selectedItem=inventoryPage*pageSize;}GUI.enabled=enabled;
   GUI.Label(new Rect(100,176,70,18),(inventoryPage+1)+" / "+pages,text);}
   if(items.Count>0){selectedItem=Mathf.Clamp(selectedItem,0,items.Count-1);var item=items[selectedItem];GUI.Label(new Rect(20,195,216,24),item.Name+(item.Quantity>1?" x"+item.Quantity:""),text);
    if (PCGamepadInput.Active) { PCGamepadInput.Prompt(new Rect(20,220,72,22),PadGlyph.South,T("Examine"),text); PCGamepadInput.Prompt(new Rect(94,220,72,22),PadGlyph.West,T("Use"),text); }
    else { if(ActionButton(new Rect(20,220,70,22),T("Examine"))){ExamineSelectedInventoryItem();return;}
    GUI.enabled=enabled&&(target!=null||item.Special);bool use=ActionButton(new Rect(94,220,70,22),T("Use"));GUI.enabled=enabled;if(use){UseSelectedInventoryItem();return;} }
   }else GUI.Label(new Rect(20,195,216,20),T("No items"),text);
   if (PCGamepadInput.Active) PCGamepadInput.Prompt(new Rect(168,220,68,22),PadGlyph.East,T("Exit"),text);
   else if (ActionButton(new Rect(168, 220, 68, 22), new GUIContent(T("Back")), ""))
   {
       inventoryOpen = false;
       audioPlayer?.UIHook("ui.inventory.close", "ui.back");
   }
  }
  bool Arrow(Rect r,string id,string fallback){return images.TryGetValue(id,out var t)?ActionButton(r,new GUIContent(t)):ActionButton(r,fallback);}
  void DrawGateSelection(){if(runtime.RoomId!="gatePuzzle"||ScriptValue.Int(runtime.State.Get("ok"))==0)return;int i=runtime.Gate.Selected;if(i<0)return;var d=runtime.Objects[i+5].Definition;var old=GUI.color;GUI.color=new Color32(0,128,137,255);GUI.DrawTexture(new Rect(d.X,d.Y,d.A,2),white);GUI.DrawTexture(new Rect(d.X,d.Y+d.B-2,d.A,2),white);GUI.DrawTexture(new Rect(d.X,d.Y,2,d.B),white);GUI.DrawTexture(new Rect(d.X+d.A-2,d.Y,2,d.B),white);GUI.color=old;}
  bool GateInput(){var e=Event.current;if(PCGamepadInput.Type(e)!=EventType.MouseDown||PCGamepadInput.ButtonIndex(e)!=0)return false;
   var pos=PCGamepadInput.Position;
   for(int i=0;i<4;i++){var d=runtime.Objects[i+5].Definition;
    if(new Rect(d.X,d.Y,d.A+1,d.B+1).Contains(pos)){trace.WriteLine("GATE INPUT pillar="+i+" x="+pos.x+" y="+pos.y);PCGamepadInput.Use(e);runtime.GateClick(runtime.Objects[i+9]);return true;}}
   return false;
  }
  bool Hit(RoomObjectState o,Vector2 pos)=>TryHitBounds(o,out var bounds)&&bounds.Contains(pos);
  private bool IsDirectNameplateControl(RoomObjectState o) => gameRuntime.IsSequel &&
      runtime.RoomId=="puzzleNamePlate" && Orphan2PuzzleControls.IsNameplateControl(runtime,o);
  private RoomObjectState FindHitObject(Vector2 position)
  {
      // Direct puzzle controls take precedence over overlapping examine regions.
      // All other rooms keep original reverse draw-order priority.
      var hits=runtime.Objects.AsEnumerable().Reverse().Where(o=>Hit(o,position));
      if(gameRuntime.IsSequel&&runtime.RoomId=="puzzleNamePlate")
      {
          var direct=hits.FirstOrDefault(IsDirectNameplateControl);
          if(direct!=null)return direct;
      }
      return hits.FirstOrDefault();
  }
  private string PuzzleView => "room-puzzle:"+runtime.RoomId;
  private bool DrawPuzzleInput()
  {
      if(inventoryOpen||target!=null)return false;
      bool puzzle=IsSequelPuzzle||PuzzleExitScript()!=null||runtime.RoomId=="gatePuzzle";
      if(!puzzle)return false;
      PCGamepadInput.BeginPuzzleTargets(PuzzleView);
      try
      {
          if(PCGamepadInput.CollectingPuzzleTargets&&!runtime.Busy&&GUI.enabled)
          {
              // Resolve the exit first, so it cannot compete with its replacement button.
              var puzzleExit=FindPuzzleExitObject();
              // Cache bounds once per repaint: some old navigation hitboxes
              // consult an existing read-only action property when calculated.
              var candidates=new List<(RoomObjectState item,Rect bounds)>();
              foreach(var obj in runtime.Objects.AsEnumerable().Reverse())
                  if(TryHitBounds(obj,out Rect box))
                  {
                      box=Rect.MinMaxRect(Mathf.Max(0,box.xMin),Mathf.Max(0,box.yMin),Mathf.Min(SceneWidth,box.xMax),Mathf.Min(SceneHeight,box.yMax));
                      if(box.width>0&&box.height>0)candidates.Add((obj,box));
                  }
              RoomObjectState OwnerAt(Vector2 pos)
              {
                  // The synthetic close button owns this area, not the
                  // original hotspot underneath it.
                  if((puzzleExit!=null||gameRuntime.IsSequel&&runtime.RoomId=="lightWaitingRoomDrawing"&&runtime.History.Count>0) &&
                      new Rect(4,4,26,26).Contains(ToDisplay(pos)))return null;
                  if(gameRuntime.IsSequel&&runtime.RoomId=="puzzleNamePlate")
                      foreach(var candidate in candidates)
                          if(candidate.bounds.Contains(pos)&&IsDirectNameplateControl(candidate.item))return candidate.item;
                  foreach(var candidate in candidates)
                      if(candidate.bounds.Contains(pos))return candidate.item;
                  return null;
              }
              foreach(var candidate in candidates)
              {
                  var obj=candidate.item;var bounds=candidate.bounds;
                  if(ReferenceEquals(obj,puzzleExit))continue;
                  if(!runtime.HasSlot(obj,32) && !runtime.HasSlot(obj,9) && !runtime.HasSlot(obj,10) &&
                      !runtime.HasSlot(obj,11) && !runtime.HasSlot(obj,12) && !runtime.HasSlot(obj,13) &&
                      !runtime.HasSlot(obj,15) && !runtime.HasSlot(obj,16) && !runtime.HasSlot(obj,17))continue;
                  Vector2 point=bounds.center;
                  if(!ReferenceEquals(OwnerAt(point),obj))
                  {
                      bool found=false;float nearest=float.MaxValue;
                      for(int iy=1;iy<=3;iy++)for(int ix=1;ix<=3;ix++)
                      {
                          var samplePoint=new Vector2(bounds.x+bounds.width*ix/4f,bounds.y+bounds.height*iy/4f);
                          if(!ReferenceEquals(OwnerAt(samplePoint),obj))continue;
                          float d=(samplePoint-bounds.center).sqrMagnitude;
                          if(d<nearest){nearest=d;point=samplePoint;found=true;}
                      }
                      if(!found)continue;
                  }
                  var display=ToDisplay(point);
                  if(InsideRoom(display))PCGamepadInput.RegisterPuzzleTarget(new Rect(display.x-.5f,display.y-.5f,1,1));
              }
              if(runtime.RoomId=="gatePuzzle"&&runtime.Objects.Count>=13)
                  for(int i=0;i<4;i++)
                  {
                      var d=runtime.Objects[i+5].Definition;
                      PCGamepadInput.RegisterPuzzleTarget(new Rect(d.X,d.Y,d.A+1,d.B+1));
                  }
          }
          if(DrawPuzzleExit())return true;
          if(runtime.RoomId=="gatePuzzle"&&runtime.Objects.Count>=13&&GateInput())return true;
          return false;
      }
      finally {PCGamepadInput.EndPuzzleTargets();}
  }
  bool TryHitBounds(RoomObjectState o,out Rect bounds){bounds=default;var d=o.Definition;if(!o.Active||!o.Eligible||d.Script==null)return false;if(runtime.RoomId=="gatePuzzle"&&d.Index>=5&&d.Index<=8)return false;if(gameRuntime.IsSequel&&d.Type==4)return false;if(gameRuntime.IsSequel&&ReferenceEquals(o,sequelPuzzleExit))return false;if(d.Type==2||d.Type==4||d.Type==3){bounds=new Rect(d.X,d.Y,d.A+1,d.B+1);if(gameRuntime.IsSequel&&d.Type==2&&bounds.yMax>=SceneHeight&&runtime.HasSlot(o,30)&&runtime.HasSlot(o,32))bounds.yMin=Mathf.Max(0,bounds.yMax-Mathf.Max(18,bounds.height));if(!gameRuntime.IsSequel&&bounds.yMax>=255&&NavigationCursor(o)!=null){if(PuzzleExitScript()!=null||IsMapView)return false;float height=bounds.height*1.75f;bounds.yMin=Mathf.Max(0,bounds.yMax-height);}return bounds.width>0&&bounds.height>0;}if(runtime.RoomId=="gatePuzzle"&&d.Type==1&&d.Index>=9&&d.Index<=12){bounds=new Rect(d.X-10,117,21,63);return true;}if(d.Type!=1||!runtime.HasSlot(o,32)&&!runtime.HasSlot(o,9)&&!runtime.HasSlot(o,10)&&!runtime.HasSlot(o,17)&&!(gameRuntime.IsSequel&&(runtime.HasSlot(o,11)||runtime.HasSlot(o,12)||runtime.HasSlot(o,13)||runtime.HasSlot(o,15))))return false;string id=ScriptValue.Str(o.Graphic);if(id==null||!images.TryGetValue(id,out var t))return false;var a=anchors[id];if(gameRuntime.IsSequel){int w=W(t),h=H(t),dx=a.x,dy=a.y;switch(d.A){case 1:dx=w-a.x;break;case 2:dx=h-a.y;dy=a.x;break;case 3:dx=h-a.y;dy=w-a.x;break;case 4:dx=w-a.x;dy=h-a.y;break;case 5:dy=h-a.y;break;case 6:dx=a.y;dy=w-a.x;break;case 7:dx=a.y;dy=a.x;break;}bool swap=d.A==2||d.A==3||d.A==6||d.A==7;bounds=new Rect(d.X-dx,d.Y-dy,swap?h:w,swap?w:h);return bounds.width>0&&bounds.height>0;}bounds=new Rect(d.X-(d.A==1?W(t)-a.x:a.x),d.Y-a.y,W(t),H(t));return bounds.width>0&&bounds.height>0;}
  void OnDestroy(){dialogueSkin?.Dispose();InterfacePalette.Clear();worldAtmosphere.Dispose();ReleaseExpandedMaps();borrowedTimingArt?.Dispose();ReleaseBorrowedNotebook();ReleaseBorrowedSelector();ReleaseSequelInteractionIcons();ReleaseEnhancedCombatResources();paletteDatabase?.Dispose();if(sideHud!=null)Destroy(sideHud);if(sequelLeftHud!=null)Destroy(sequelLeftHud);if(sequelRightHud!=null)Destroy(sequelRightHud);if(titleDoll!=null)Destroy(titleDoll);if(titleLogo!=null)Destroy(titleLogo);trace?.Dispose();foreach(var t in images.Values)Destroy(t);foreach(var t in temporaryHudIcons.Values)Destroy(t);foreach(var t in transformedRoomImages.Values)Destroy(t);}
 }
}
