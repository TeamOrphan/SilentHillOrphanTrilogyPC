using System;
using System.Collections.Generic;
using System.IO;
namespace SilentHillPort.Core {
 public static class SchedulerProbe {
  static void Check(bool ok,string message){if(!ok)throw new InvalidDataException(message);}
  public static string Run(string root,ScriptDatabase db,LocalizationDatabase lan){
   var log=new AuditLog(root,"runtime");var trace=new List<string>();var checks=new List<string>();var state=new GameState();var s=new GameScriptScheduler(state,lan,trace.Add);
   string summary;
   try {
    var c=s.Start(db.Get("setupScript"),7);Check(c.Status==ExecutionStatus.Transition&&s.Host.ConsumeTransition()=="control","setup transition");state.CurrentRoom="control";
    c=s.Start(db.Get("gc"),7);int dialogues=0;
    while(s.Active!=null){var r=s.Host.PendingUI;Check(r!=null&&r.Opcode==13,"tutorial dialogue expected");Check(r.Speaker==null,"tutorial speakerless");Check(r.Operands[0].Equals("$j"+"456789abcdef"[dialogues]),"tutorial order");
     if(dialogues==0){bool busy=false;try{s.Start(db.Get("gc"),7);}catch(InvalidOperationException){busy=true;}Check(busy,"competing start rejected");Check(!s.CompleteUI(r.Id+1),"stale UI token rejected");Check(s.Tick(100)==null,"dialogue must wait");}
     Check(s.CompleteUI(r.Id),"dialogue completion");Check(!s.CompleteUI(r.Id),"duplicate completion rejected");Check(s.Active!=null,"completion must be deferred");c=s.Tick(0);dialogues++;Check(dialogues<=12,"tutorial loop");}
    Check(dialogues==12&&c.Status==ExecutionStatus.Transition&&s.Host.ConsumeTransition()=="intro","tutorial completion");Check(state.Get("ql")=="11"&&state.Get("sys_battleState")=="0","tutorial final state");checks.Add("PASS tutorial: 12 dialogue requests; busy/stale/duplicate checks; transition intro");state.CurrentRoom="intro";
    c=s.Start(db.Get("2q"),7);Check(c.Status==ExecutionStatus.WaitingTimer,"intro timer");Check(s.Tick(149)==null,"timer early");c=s.Tick(1);int narratives=0;
    while(s.Active!=null){var r=s.Host.PendingUI;Check(r!=null&&r.Opcode==55&&r.DurationMilliseconds==5700,"narrative duration");if(narratives%2==0){Check(s.Tick(5699)==null,"narrative early");c=s.Tick(1);}else{Check(s.CompleteUI(r.Id),"manual narrative completion");Check(!s.CompleteUI(r.Id),"duplicate narrative completion");Check(s.Active!=null,"deferred narrative completion");c=s.Tick(0); }Check(++narratives<=6,"narrative loop");}
    Check(narratives==6&&c.Status==ExecutionStatus.Transition&&s.Host.ConsumeTransition()=="0","intro completion");checks.Add("PASS intro: 150ms timer; six 5700ms narratives (alternating automatic/manual); transition 0");state.CurrentRoom="0";
    c=s.Start(db.Get("2w"),10);Check(c.Status==ExecutionStatus.WaitingUI&&s.Host.PendingUI.Opcode==21&&state.Quantity("invMap")==1,"map acquisition");Check(s.CompleteUI(s.Host.PendingUI.Id),"acquisition complete");c=s.Tick(0);Check(c.Status==ExecutionStatus.Stopped&&state.Get("mh")=="1","acquisition resume");checks.Add("PASS map acquisition notification");
    c=s.Start(db.Get("invMap"),9);Check(c.Status==ExecutionStatus.WaitingUI&&s.Host.PendingUI.Opcode==25,"map menu");var id=s.Host.PendingUI.Id;Check(!s.CompleteUI(id,99),"invalid menu choice");Check(s.CompleteUI(id,2),"valid menu choice");c=s.Tick(0);Check(c.Status==ExecutionStatus.Transition&&s.Host.ConsumeTransition()=="floor2","map selection branch");checks.Add("PASS menu choice 2 -> floor2");
    c=s.Start(db.Get("gc"),7);id=s.Host.PendingUI.Id;s.Cancel();Check(s.Active==null&&!s.CompleteUI(id)&&s.Tick(10000)==null,"cancel continuation");checks.Add("PASS cancellation");
    var skipState=new GameState();var skipScheduler=new GameScriptScheduler(skipState,lan,trace.Add);
    c=skipScheduler.Start(db.Get("gc"),7);Check(skipScheduler.SkipSequence(skipScheduler.Host.PendingUI.Id),"skip tutorial accepted");
    int ticks=0;while(skipScheduler.Active!=null){c=skipScheduler.Tick(0);Check(++ticks<=12,"skip tutorial bounded");}
    Check(ticks==12&&c.Status==ExecutionStatus.Transition&&skipScheduler.Host.ConsumeTransition()=="intro"&&skipState.Get("ql")=="11"&&skipState.Get("sys_battleState")=="0","skip tutorial final state");
    c=skipScheduler.Start(db.Get("2q"),7);skipScheduler.Tick(150);Check(skipScheduler.SkipSequence(skipScheduler.Host.PendingUI.Id),"skip intro accepted");
    ticks=0;while(skipScheduler.Active!=null){c=skipScheduler.Tick(0);Check(++ticks<=6,"skip intro bounded");}
    Check(ticks==6&&c.Status==ExecutionStatus.Transition&&skipScheduler.Host.ConsumeTransition()=="0"&&skipState.Get("mg")=="0","skip intro final state");
    Check(skipScheduler.Now==150,"skip intro no narrative wait");checks.Add("PASS skip tutorial and intro: original transitions and flags preserved");summary="PASS Phase 3 scheduler\n"+string.Join("\n",checks);
   }catch(Exception ex){summary="FAIL Phase 3 scheduler\n"+string.Join("\n",checks)+"\n"+ex;}
   log.Write("scheduler_summary.txt",summary);log.Write("scheduler_trace.txt",string.Join("\n",trace));log.Write("scheduler_state.json",state.Snapshot());if(summary.StartsWith("FAIL"))throw new InvalidDataException(summary);return summary;
  }
 }
}
