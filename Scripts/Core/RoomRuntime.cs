using System;
using System.Collections.Generic;
using System.Linq;
namespace SilentHillPort.Core {
 public sealed class RoomObjectState {
  public RoomObjectDefinition Definition; public bool Active=true,Eligible=true; public object Graphic; public bool Overlay,Horizontal=true; public object[] OverlayTiles; public int Color=0xffffff,Repetitions; public object[][] Animations=new object[7][]; public long[] AnimationStart=new long[7];
 }
 // Serialized callback passes: pause at a suspension and continue the same pass on resume.
 public abstract class RoomRuntime {
  protected abstract CombatController CreateCombat(Action<string> trace);
  protected abstract bool UsesOriginalCombat { get; }
  protected abstract bool UsesPaintingTimer { get; }
  protected virtual string ResolveDestination(string destination) => destination;

  // Called only after the foreground scheduler and room refresh are stable.
  // A game-specific handler may consume this tick without running baseline combat.
  protected virtual bool AdvanceSpecialRoom() => false;
  protected virtual void OnNativePresentation(int opcode) { }
  protected virtual bool NativeTitlePending => false;
  protected virtual string FirstAidGraphic => "h0";

  public virtual void RequestWeaponTargetBypass()
  {
  }

  protected abstract ScriptRuntimeHost CreateHost(GameState state, LocalizationDatabase localization, Action<string> trace);
  public readonly GameState State=new GameState(); public readonly GatePuzzleHandler Gate; public readonly GameScriptScheduler Scheduler; public readonly List<RoomObjectState> Objects=new List<RoomObjectState>(); public readonly List<string> History=new List<string>();
  readonly RoomDatabase rooms; readonly ScriptDatabase scripts; readonly Action<string> log; readonly HashSet<string> initialized=new HashSet<string>();
  static readonly int[] slots={6,5,3,38,39,41,36,18,19,20,21,22,23,53,7}; int index,step; bool entering,passing; RoomObjectState periodic; long periodicAt; public string Error; public Action<ScriptExecutionContext,int,object[]> Effects; public Action<string[]> AudioHook; internal void Sound(params string[] hooks)=>AudioHook?.Invoke(hooks); public Action<ScriptExecutionContext> Checkpoint; RoomObjectState queued; int queuedSlot; bool battleRequested; public CombatController Combat {get;} bool resolvingDeath; public long NoticeSequence {get; private set;}
  public int NoticeLocalizationIndex {get; private set;} = -1;
  public string Notice {get;private set;} public long NoticeUntil {get;private set;} public void ShowNotice(string text){NoticeSequence++;NoticeLocalizationIndex=-1;Notice=text;NoticeUntil=Scheduler.Now+3000;log?.Invoke("NOTICE "+text);} public string RoomId=>State.CurrentRoom; public bool ForegroundBusy=>resolvingDeath||Scheduler.Active!=null||Scheduler.Host.TransitionRoom!=null; public bool DeathInProgress=>resolvingDeath; public bool PresentationReady=>!passing&&!State.Dirty; public bool Busy=>passing||State.Dirty||ForegroundBusy;
  protected RoomRuntime(RoomDatabase rooms,ScriptDatabase scripts,LocalizationDatabase lan,Action<string> log){Combat=CreateCombat(log);State.ItemAdded=(id,n)=>Sound("item.pickup."+id,"item.pickup");
   State.ItemRemoved = (id, count) =>
   {
       if (IsFirstAidItem(id))
           Sound("ui.firstaid");
       else Sound("item.consume." + id, "item.consume");
   };this.rooms=rooms;this.scripts=scripts;this.log=log;Gate=new GatePuzzleHandler(State,log);Scheduler=new GameScriptScheduler(State,lan,log,CreateHost);Scheduler.Host.Popup=text=>{ShowNotice(text);NoticeLocalizationIndex=Scheduler.Host.PopupLocalizationIndex;};Scheduler.Host.ItemName=id=>{var c=new GameScriptInterpreter(State,new NameHost()).ExecuteEntry(scripts.Get(id),1,id);Check(c);if(c.Status!=ExecutionStatus.Returned)throw new InvalidOperationException("Invalid item name "+id);return lan.Resolve(ScriptValue.Str(c.Result));};Scheduler.Host.ItemGraphic=id=>{var c=new GameScriptInterpreter(State,new NameHost()).ExecuteEntry(scripts.Get(id),4,null);return c.Status==ExecutionStatus.Returned?ScriptValue.Str(c.Result):null;};Scheduler.Host.Presentation=(c,op,a)=>{if(op==50&&c.Owner is RoomObjectState o){o.Repetitions=a.Length==0?1:ScriptValue.Int(a[0]);o.AnimationStart[6]=Scheduler.Now; Sound("environment.animation." + RoomId + "." + o.Definition.Script + ".start", "environment.animation.start"); if(UsesPaintingTimer&&o.Definition.Script=="2t"&&State.Get("pc_painting_started")=="0")State.Set("pc_painting_started",1);} if(op==30)battleRequested=true;if(op==39){State.BattleMode=false;battleRequested=false;}if(op==48)Checkpoint?.Invoke(c);if(op==30||op==39||op==38)OnNativePresentation(op);Effects?.Invoke(c,op,a);};}
  sealed class NameHost : IScriptHost {public object Execute(ScriptExecutionContext c,int op,object[] a){throw new InvalidOperationException("Unexpected item name host opcode "+op);}}
  public void Load(string id){if(!rooms.Rooms.TryGetValue(id,out var d))throw new InvalidOperationException("Unknown room "+id);Scheduler.Cancel();queued=null;Notice=null;battleRequested=false;Combat.Reset();resolvingDeath=false;State.BattleMode=false;State.CurrentRoom=id;if(id=="gatePuzzle")Gate.Reset();Objects.Clear();foreach(var o in d.Objects)Objects.Add(new RoomObjectState{Definition=o,Graphic=o.Graphic});initialized.Clear();periodic=null;index=step=0;entering=passing=true;State.Dirty=false;log?.Invoke("ROOM "+id);}
  static bool IsMapRoom(string id)=>id=="floor1"||id=="floor2"||id=="floor_base";
  public void OpenCurrentMap(){if(Busy||IsMapRoom(RoomId)||State.Quantity("invMap")<=0)return;if(ScriptValue.Int(State.Get("m6"))!=0&&ScriptValue.Int(State.Get("s_animCursor"))==0){ItemAction("invMap",9);return;}string id=State.Get("var_floor");if(!IsMapRoom(id)){ItemAction("invMap",9);return;}History.Add(RoomId);Load(id);}
  public void SwitchMapFloor(string id){if(Busy||!IsMapRoom(RoomId)||!IsMapRoom(id)||id==RoomId)return;Load(id);}
  public void CloseMap(){if(Busy||!IsMapRoom(RoomId)||History.Count==0)return;int i=History.Count-1;while(i>=0&&IsMapRoom(History[i]))i--;if(i<0)return;string id=History[i];History.RemoveRange(i,History.Count-i);State.Set("m9",0);Load(id);}
  void Check(ScriptExecutionContext c){if(c!=null&&c.Status==ExecutionStatus.Faulted)throw new InvalidOperationException(c.Error);}
  void Transition(){var a=Scheduler.Host.TransitionOperands;string id=Scheduler.Host.ConsumeTransition();if(id=="back"){if(History.Count==0){log?.Invoke("BACK empty");return;}id=History[History.Count-1];History.RemoveAt(History.Count-1);}else if(a.Length>2&&ScriptValue.Int(a[2])!=0&&RoomId!=null&&(History.Count==0||History[History.Count-1]!=RoomId))History.Add(RoomId);id = ResolveDestination(id);
   string previous = RoomId;
   Sound("navigation." + previous + "." + id, "navigation.move");
   if (!IsMapRoom(previous) && !IsMapRoom(id))
   {
       Sound("nav.exit.room." + previous, "nav.exit.room");
       Sound("nav.enter.room." + id, "nav.enter.room");
   }
   Load(id);
  }
  public void Tick(long ms){if(Error!=null)return;try{if(UsesPaintingTimer&&State.Get("pc_painting_started")!="0")State.Set("pc_painting_elapsed",(int)Math.Min(32400L,ScriptValue.Int(State.Get("pc_painting_elapsed"))+Math.Max(0,ms)));var resumed=Scheduler.Tick(ms);Check(resumed);if(resumed!=null&&resumed.Owner is RoomObjectState ro){Apply(ro,resumed.Slot,resumed);CheckItemResult(resumed);}if(Scheduler.Host.TransitionRoom!=null){Transition();return;}if(Scheduler.Active!=null||NativeTitlePending)return;
   Combat.UpdateReload();
   if(resolvingDeath&&ScriptValue.Int(State.Get("deathAnim"))==0){resolvingDeath=false;State.BattleMode=false;State.Set("sys_battleState",0);State.Dirty=true;log?.Invoke("COMBAT COMPLETE "+RoomId);}
   if(!passing&&State.Dirty){passing=true;index=step=0;State.Dirty=false;}
   if(passing){while(index<Objects.Count){var o=Objects[index];var d=o.Definition;if(d.Script==null){index++;step=0;continue;}var s=scripts.Get(d.Script);if(step==slots.Length){if(periodic==null&&s.Entries.ContainsKey(56)){periodic=o;periodicAt=Scheduler.Now+500;}index++;step=0;continue;}int slot=slots[step++];if(slot==7&&(!entering||!initialized.Add(d.Script)))continue;if(slot==3&&d.Type!=1||slot==36&&d.Type!=4||slot==38&&d.Type!=1)continue;if(!s.Entries.ContainsKey(slot))continue;var c=Scheduler.Start(s,slot,null,o);Check(c);Apply(o,slot,c);if(Scheduler.Host.TransitionRoom!=null){Transition();return;}if(Scheduler.Active!=null||NativeTitlePending)return;}passing=entering=false;log?.Invoke("ROOM PASS " + RoomId + " dirty=" + State.Dirty);}
   if(State.Dirty)return;
   if (AdvanceSpecialRoom()) return;
   if(queued!=null){var o=queued;queued=null;if(queuedSlot==-32)GateClick(o);else Activate(o,queuedSlot);return;}
   if(!resolvingDeath&&Combat.Active&&ScriptValue.Int(State.Get("deathAnim"))!=0){CombatDeath(Combat.Monster);return;}
   if(!resolvingDeath){
    var monster=Objects.FirstOrDefault(o=>o.Definition.Script=="6z"&&o.Eligible&&o.Active);
    string hp=State.Get("ny");
    bool living=monster!=null&&hp!="0"&&ScriptValue.Int(State.Get(hp))>0&&ScriptValue.Int(State.Get("nu"))!=0&&State.Get("enemy_dead")!="0"&&ScriptValue.Int(State.Get(State.Get("enemy_dead")))==0&&ScriptValue.Int(State.Get("deathAnim"))==0;
    if(UsesOriginalCombat && living){battleRequested=false;Combat.Step(monster,ms);if(Scheduler.Active!=null||Scheduler.Host.TransitionRoom!=null||State.Dirty||resolvingDeath)return;}
    else if(Combat.Active){Combat.Reset();State.BattleMode=false;}
   }
   if (Combat.AimPaused) return;
   if(periodic!=null&&Scheduler.Now>=periodicAt&&!State.Dirty){periodicAt=Scheduler.Now+500;Check(Scheduler.Start(scripts.Get(periodic.Definition.Script),56,null,periodic));}
  }catch(Exception e){Error=e.ToString();log?.Invoke("ROOM FAULT "+Error);}}
  internal ScriptExecutionContext CombatSlot(RoomObjectState o,int slot,object fallback=null,string criticalHealthKey=null,float criticalMultiplier=1f){var c=Scheduler.Start(scripts.Get(o.Definition.Script),slot,fallback,o,criticalHealthKey,criticalMultiplier);Check(c);Apply(o,slot,c);return c;}
  internal void CombatDeath(RoomObjectState o){Sound("monster.death."+o.Definition.Script,"combat.monster.death","monster.death");resolvingDeath=true;Combat.ResetForDeath();State.BattleMode=true;if(Scheduler.Active==null&&Scheduler.Host.TransitionRoom==null)CombatSlot(o,18);State.Dirty=true;}
  internal void CombatSound(){string id=State.Get("sys_gunShotSound");if(id!="0")Effects?.Invoke(null,57,new object[]{id});else Sound("combat.gunshot");}
  void Apply(RoomObjectState o,int slot,ScriptExecutionContext c){if(c.Status!=ExecutionStatus.Returned)return;var v=c.Result;switch(slot){case 6:o.Eligible=ScriptValue.Int(v)!=0;break;case 5:o.Active=ScriptValue.Int(v)!=0;break;case 3:if(v!=null)o.Graphic=v;break;case 38:o.Overlay=ScriptValue.Int(v)!=0;break;case 39:o.Horizontal=ScriptValue.Int(v)!=0;break;case 41:o.OverlayTiles=v as object[];break;case 36:if(v!=null)o.Color=ScriptValue.Int(v);break;default:int ch=slot==53?6:slot>=18&&slot<=23?slot-18:-1;if(ch>=0&&ch<7){var a=v as object[];var old=o.Animations[ch];if(a!=null&&(a.Length%4!=0))throw new InvalidOperationException("Invalid animation array");if(old==null?a!=null:a==null||!old.SequenceEqual(a)){o.Animations[ch]=a;o.AnimationStart[ch]=Scheduler.Now;}}break;}}
  // Render-only snapshot for an entry conversation that suspends the callback pass.
  // Never advance the real interpreter or replay entry events to obtain graphics.
  public List<RoomObjectState> PreviewEntryVisuals(){
   var state=new GameState{CurrentRoom=State.CurrentRoom,SelectedItem=State.SelectedItem,BattleMode=State.BattleMode,MenuResult=State.MenuResult};
   foreach(var v in State.Variables)state.Set(v.Key,v.Value);
   foreach(var v in State.Inventory)state.Add(v.Key,v.Value);
   foreach(var v in State.Settings)state.Settings[v.Key]=(object[])v.Value.Clone();
   foreach(var v in State.ActionKeys)state.ActionKeys[v.Key]=v.Value;
   var vm=new GameScriptInterpreter(state,new NameHost());
   var result=new List<RoomObjectState>();
   foreach(var original in Objects){
    var o=new RoomObjectState{Definition=original.Definition,Graphic=original.Graphic,Active=original.Active,Eligible=original.Eligible,Overlay=original.Overlay,Horizontal=original.Horizontal,OverlayTiles=original.OverlayTiles,Color=original.Color,Repetitions=original.Repetitions,Animations=(object[][])original.Animations.Clone(),AnimationStart=(long[])original.AnimationStart.Clone()};
    result.Add(o);var d=o.Definition;if(d.Script==null)continue;var script=scripts.Get(d.Script);
    foreach(int slot in slots){if(slot==7||slot==3&&d.Type!=1||slot==36&&d.Type!=4||slot==38&&d.Type!=1||!script.Entries.ContainsKey(slot))continue;
     // Eligibility callbacks can contain narrative or puzzle side effects; not needed for drawing.
     if(slot==6)continue;
     try{var c=vm.ExecuteEntry(script,slot,null,o);if(c.Status==ExecutionStatus.Returned)Apply(o,slot,c);else if(slot==5)o.Active=false;}catch(Exception){if(slot==5)o.Active=false;}
    }
   }
   return result;
  }
  public object Query(string id,int slot,object fallback=null,RoomObjectState owner=null){
   if(Busy||Error!=null)return fallback;
   var c=Scheduler.Start(scripts.Get(id),slot,fallback,owner);Check(c);
   if(c.Status!=ExecutionStatus.Returned)throw new InvalidOperationException("Non-returning property "+id+":"+slot);return c.Result;
  }
  public string PreviewItemProperty(string id, int slot)
  {
      if (!scripts.Scripts.TryGetValue(id, out var script) || !script.Entries.ContainsKey(slot)) return null;
      var copy = new GameState { CurrentRoom = RoomId, SelectedItem = id, BattleMode = State.BattleMode };
      foreach (var pair in State.Variables) copy.Set(pair.Key, pair.Value);
      foreach (var pair in State.Inventory) copy.Add(pair.Key, pair.Value);
      foreach (var pair in State.Settings) copy.Settings[pair.Key] = (object[])pair.Value.Clone();
      foreach (var pair in State.ActionKeys) copy.ActionKeys[pair.Key] = pair.Value;
      try
      {
          var context = new GameScriptInterpreter(copy, new NameHost()).ExecuteEntry(script, slot, null);
          return context.Status == ExecutionStatus.Returned ? ScriptValue.Str(context.Result) : null;
      }
      catch (Exception) { return null; }
  }

  // Identify the original first-aid item by its inventory icon, not a guessed script ID.
  bool IsFirstAidItem(string id){
   if(!scripts.Scripts.TryGetValue(id,out var script)||!script.Entries.ContainsKey(4)||!script.Entries.ContainsKey(45))return false;
   var c=new GameScriptInterpreter(State,new NameHost()).ExecuteEntry(script,4,null);
   return c.Status==ExecutionStatus.Returned&&ScriptValue.Str(c.Result)==FirstAidGraphic;
  }
  public int FirstAidCount(){
   int count=0;
   foreach(var pair in State.Inventory)if(pair.Value>0&&IsFirstAidItem(pair.Key))count+=pair.Value;
   return count;
  }
  public string FirstAidItem(){
   if(Busy||Error!=null)return null;
   foreach(var pair in State.Inventory)if(pair.Value>0&&IsFirstAidItem(pair.Key))return pair.Key;
   return null;
  }
  public void UseFirstAid(){if(Combat.PlayerDead)return;var id=FirstAidItem();if(id!=null)ItemAction(id,45);}
  public void ItemAction(string id, int slot, RoomObjectState target = null)
  {
      if (Busy || Error != null || State.Quantity(id) <= 0)
          return;
      if (target != null && (!target.Active || !target.Eligible))
          return;

      if ((slot == 16 || slot == 45) && !IsFirstAidItem(id))
          Sound(target != null ? "item.use." + id + "." + target.Definition.Script : "item.use." + id,
              "item.use." + id, "item.use");
      State.SelectedItem = id;
      log?.Invoke("ITEM " + id + " slot=" + slot + " target=" + target?.Definition.Script);
      if (target != null)
      {
          var context = Scheduler.Start(scripts.Get(target.Definition.Script), 16, 0, target);
          Check(context);
          CheckItemResult(context);
      }
      else
      {
          Check(Scheduler.Start(scripts.Get(id), slot, null));
      }
  }

  void CheckItemResult(ScriptExecutionContext context)
  {
      if (context.Slot != 16)
          return;

      string id = State.SelectedItem;
      if (context.Status == ExecutionStatus.Returned)
      {
          if (ScriptValue.Equal(context.Result, 0))
          {
              Sound("item.failed." + id, "item.use.fail", "item.failed");
              Scheduler.Host.FailItem(State.Get("s_use"));
          }
          else if (context.Result != null)
          {
              Sound("item.success." + id, "item.use.success", "item.success");
          }
      }
      else if (context.Status == ExecutionStatus.Transition)
      {
          Sound("item.success." + id, "item.use.success", "item.success");
      }
  }
  public void GateClick(RoomObjectState o){
   if(RoomId!="gatePuzzle"||o.Definition.Index<9||o.Definition.Index>12||ForegroundBusy||Error!=null)return;
   if(!Gate.Enabled){QueueActivation(o,32);return;}
   if (Gate.Click(o.Definition.Index-9))
       Sound("puzzle.gate.switch." + (o.Definition.Index-9), "puzzle.gate.switch");
  }
  public void QueueActivation(RoomObjectState o,int slot){if(!Busy)Activate(o,slot);else if(!ForegroundBusy){queued=o;queuedSlot=slot;}}
  public void Activate(RoomObjectState o, int slot)
  {
      if (Busy || Error != null || !o.Active || !o.Eligible || o.Definition.Script == null)
          return;

      if (!HasSlot(o, slot))
          return;

      string interactionType = null;
      switch (slot)
      {
          case 9: interactionType = "E"; break;
          case 17: interactionType = "M"; break;
          case 10:
          case 11:
          case 12:
          case 13:
          case 15: interactionType = "H"; break;
      }

      if (interactionType != null)
          Sound("interaction." + RoomId + "." + o.Definition.Script + "." + interactionType,
              interactionType == "E" ? "interaction.eye" : interactionType == "H" ? "interaction.hand" : "interaction.mouth");
      else if (slot == 32)
          Sound("puzzle." + RoomId + "." + o.Definition.Script + ".action", "puzzle." + RoomId + ".action");

      log?.Invoke("INTERACTION room=" + RoomId + " object=" + o.Definition.Index
          + " script=" + o.Definition.Script + " slot=" + slot);
      try
      {
          Check(Scheduler.Start(scripts.Get(o.Definition.Script), slot, null, o));
      }
      catch (Exception ex)
      {
          Error = ex.ToString();
          log?.Invoke("INTERACTION FAULT " + Error);
      }
  }
  public void ActionKey(string key){if(Busy||Error!=null)return;if(State.ActionKeys.TryGetValue(key,out var id))Check(Scheduler.Start(scripts.Get(id),32,null));}
  public bool ChangeFocus(RoomObjectState old,RoomObjectState next){if(Busy)return false;if(old!=null&&HasSlot(old,55))Check(Scheduler.Start(scripts.Get(old.Definition.Script),55,null,old));if(ForegroundBusy)return false;if(next!=null&&HasSlot(next,54))Check(Scheduler.Start(scripts.Get(next.Definition.Script),54,null,next));return true;}
  public void Focus(RoomObjectState o,int slot){if(o!=null&&HasSlot(o,slot)&&!Busy)Check(Scheduler.Start(scripts.Get(o.Definition.Script),slot,null,o));}
  public bool HasSlot(RoomObjectState o,int slot)=>o.Definition.Script!=null&&scripts.Get(o.Definition.Script).Entries.ContainsKey(slot);
 }
}
