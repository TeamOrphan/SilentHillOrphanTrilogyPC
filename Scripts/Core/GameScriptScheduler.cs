using System;
using System.Collections.Generic;

namespace SilentHillPort.Core {
 public sealed class ScriptUIRequest {
  public long Id {get; internal set;}
  public int Opcode {get; internal set;}
  public object[] Operands {get; internal set;}
  public int LocalizationIndex {get; internal set;} = -1;
  public string Text {get; internal set;}
  public string Speaker {get; internal set;}
  public string ItemGraphic {get; internal set;}
  public long DurationMilliseconds {get; internal set;}
 }
 // Single foreground continuation. All calls must be made on the game thread.
 public sealed class GameScriptScheduler {
  public readonly GameScriptInterpreter Interpreter;
  public readonly ScriptRuntimeHost Host;
  readonly Action<string> trace;
  public ScriptExecutionContext Active {get; private set;}
  public long Now {get; private set;}
  public long Deadline {get; private set;}
  bool completed;
  ScriptExecutionContext skipping;
  object choice;
  public GameScriptScheduler(GameState state, LocalizationDatabase localization, Action<string> trace=null, Func<GameState,LocalizationDatabase,Action<string>,ScriptRuntimeHost> hostFactory=null) {
   this.trace=trace; Host=hostFactory != null ? hostFactory(state,localization,Log) : new Orphan1GameRuntime().CreateHost(state,localization,Log); Interpreter=new GameScriptInterpreter(state,Host,Log);
  }
  void Log(string s)=>trace?.Invoke(Now+"ms "+s);
  public ScriptExecutionContext Start(ScriptDefinition script,int slot,object fallback=null,object owner=null,
      string criticalHealthKey=null,float criticalMultiplier=1f) {
   if(Active!=null) {Log("BUSY rejected "+script.Id+":"+slot);throw new InvalidOperationException("Foreground continuation already active");}
   if(Host.TransitionRoom!=null)throw new InvalidOperationException("Consume pending transition first");
   Log("START "+script.Id+":"+slot); return Accept(Interpreter.ExecuteEntry(script,slot,fallback,owner,criticalHealthKey,criticalMultiplier));
  }
  ScriptExecutionContext Accept(ScriptExecutionContext c) {
   Log("STATE "+c.Script.Id+":"+c.Slot+" "+c.Status+" next="+c.Position);
   Active=null; completed=false; choice=null;
   if(c.Status==ExecutionStatus.WaitingTimer) {Active=c;Deadline=checked(Now+Math.Max(0,c.WaitMilliseconds));Log("TIMER deadline="+Deadline);}
   else if(c.Status==ExecutionStatus.WaitingUI) {
    if(Host.PendingUI==null){c.Status=ExecutionStatus.Faulted;c.Error="UI suspension without request";}
    else {Active=c;Deadline=checked(Now+Host.PendingUI.DurationMilliseconds);Log("UI wait id="+Host.PendingUI.Id);}
   }
   if(c.Status==ExecutionStatus.Faulted) {Host.ClearUI();Log("FAULT "+c.Error);}
   return c;
  }
  // Completion is queued; interpreter resumes only on a subsequent Tick.
  public bool CompleteUI(long id,object result=null) {
   var r=Host.PendingUI;
   if(Active==null||Active.Status!=ExecutionStatus.WaitingUI||r==null||r.Id!=id||completed)return false;
   if(r.Opcode==25&&!Host.IsMenuChoice(result))return false;
   completed=true;choice=result;Log("UI complete id="+id+" result="+ScriptValue.Json(result));return true;
  }
  // Skip presentation only, never skip bytecode or automatically choose menus.
  public bool SkipSequence(long id) {
   var r=Host.PendingUI;
   if(Active==null||r==null||r.Id!=id||completed)return false;
   if(!(r.Opcode==55||(Active.Slot==7&&r.Opcode==13&&Host.CanSkipOpening(Active,Interpreter.State))))return false;
   skipping=Active;Log("SKIP sequence "+Active.Script.Id+":"+Active.Slot);return true;
  }
  public ScriptExecutionContext Tick(long elapsedMilliseconds) {
   if(elapsedMilliseconds<0)throw new ArgumentOutOfRangeException(nameof(elapsedMilliseconds));
   Now=checked(Now+elapsedMilliseconds);if(Active==null)return null;
   bool skip=ReferenceEquals(skipping,Active);
   if(Active.Status==ExecutionStatus.WaitingTimer&&Now<Deadline&&!skip)return null;
   if(Active.Status==ExecutionStatus.WaitingUI) {
    var r=Host.PendingUI;
    bool skipMessage=skip&&(r.Opcode==55||(Active.Slot==7&&r.Opcode==13&&Host.CanSkipOpening(Active,Interpreter.State)));
    if(skip&&!skipMessage){skipping=null;skip=false;}
    if(!skipMessage&&(r.Opcode==55 ? !completed&&Now<Deadline : !completed))return null;
    if(r.Opcode==25)Interpreter.State.MenuResult=choice;
    Host.ClearUI();
   }
   var c=Active;Active=null;Log("RESUME "+c.Script.Id+":"+c.Slot);var next=Accept(Interpreter.Resume(c));if(Active==null)skipping=null;return next;
  }
  public void Cancel() {skipping=null;if(Active!=null){Active.Status=ExecutionStatus.Stopped;Log("CANCEL "+Active.Script.Id);}Active=null;completed=false;choice=null;Host.ClearUI();}
 }
}
