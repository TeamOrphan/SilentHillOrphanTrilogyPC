using System;
using System.IO;
using System.Collections.Generic;
namespace SilentHillPort.Core {
 // Headless probe only: no presentation, combat, or persistence simulation.
 public sealed class BootstrapProbe : IScriptHost {
  readonly GameState state; readonly List<string> events=new List<string>();
  BootstrapProbe(GameState state){this.state=state;}
  public object Execute(ScriptExecutionContext c,int op,object[] a){events.Add("op="+op+" args="+ScriptValue.Json(a));switch(op){case 10:case 21:return null;case 22:state.CurrentRoom=ScriptValue.Str(a[0]);return null;default:throw new NotSupportedException("Probe host opcode "+op);}}
  public static string Run(string root,ScriptDatabase db){var log=new AuditLog(root,"runtime");var state=new GameState();var host=new BootstrapProbe(state);var trace=new List<string>();var vm=new GameScriptInterpreter(state,host,trace.Add);var result=vm.ExecuteEntry(db.Get("setupScript"),7);bool pass=result.Status==ExecutionStatus.Transition&&state.CurrentRoom=="control"&&state.Get("sys_health")=="5"&&state.Get("sys_ammo")=="10"&&state.Get("m5")=="$1"&&state.Quantity("invGun")==1&&state.Quantity("2j")==1&&state.ActionKeys.Count==3;string summary=(pass?"PASS":"FAIL")+" setupScript slot 7\nStatus: "+result.Status+"\n"+result.Error;log.Write("setup_summary.txt",summary);log.Write("setup_trace.txt",string.Join("\n",trace));log.Write("setup_host_events.txt",string.Join("\n",host.events));log.Write("setup_state.json",state.Snapshot());if(!pass)throw new InvalidDataException(summary);return summary;}
 }
}
