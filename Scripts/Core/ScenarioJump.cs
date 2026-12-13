using System;
namespace SilentHillPort.Core {
 public static class ScenarioJump {
  // Run original setup and narration scripts without presenting their text.
  static void Run(RoomRuntime r,ScriptDatabase db,string id,string destination){
   var s=r.Scheduler;var c=s.Start(db.Get(id),7);
   for(int i=0;s.Active!=null&&i<256;i++){
    if(s.Active.Status==ExecutionStatus.WaitingUI){var req=s.Host.PendingUI;if(req==null||(req.Opcode!=55&&!(id=="gc"&&req.Opcode==13)))throw new InvalidOperationException("Unexpected debug initialization UI: "+id);if(!s.CompleteUI(req.Id))throw new InvalidOperationException("Debug UI completion rejected");c=s.Tick(0);}
    else if(s.Active.Status==ExecutionStatus.WaitingTimer)c=s.Tick(Math.Max(0,s.Deadline-s.Now));
    else throw new InvalidOperationException("Unexpected debug initialization suspension");
   }
   if(s.Active!=null||c==null||c.Status!=ExecutionStatus.Transition||s.Host.ConsumeTransition()!=destination)throw new InvalidOperationException("Unexpected debug transition from "+id+": "+c?.Error);
  }
  public static void Initialize(RoomRuntime r,ScriptDatabase db,int scenario){
   if(scenario<0||scenario>2)throw new ArgumentOutOfRangeException(nameof(scenario));
   Run(r,db,"setupScript","control");Run(r,db,"gc","intro");Run(r,db,"2q","0");
   if(scenario==0){r.Load("0");return;}
   // Representative completed-run carryover: map and compass collected,
   // no optional consumables remaining. Ending scripts perform actual removal.
   r.State.Set("mh",1);r.State.Set("mw",1);r.State.Add("invMap",1);r.State.Add("3d",1);r.State.Add("4u",1);
   Run(r,db,"9k","2e");Run(r,db,"9m","1p");
   if(scenario==1){r.Load("1p");return;}
   Run(r,db,"moon_end","2e");Run(r,db,"cz","2b");r.Load("2b");
  }
 }
}
