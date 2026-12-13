using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
namespace SilentHillPort.Core {
 public enum ExecutionStatus { Running, Returned, Stopped, WaitingUI, WaitingTimer, Transition, Faulted }
 public sealed class ScriptExecutionContext {
  public ScriptDefinition Script; public int Slot, Position, WaitMilliseconds; public object Owner, Result; public ExecutionStatus Status; public string Error;
  internal string CriticalHealthKey; internal float CriticalMultiplier = 1f;
  internal int? ObservedEnemyHealth;

 }
 public interface IScriptHost { object Execute(ScriptExecutionContext context,int opcode,object[] operands); }
 public sealed class GameScriptInterpreter {
  public readonly GameState State; readonly IScriptHost host; readonly Action<string> trace;
  public GameScriptInterpreter(GameState state,IScriptHost host,Action<string> trace=null){State=state;this.host=host;this.trace=trace;}
  public ScriptExecutionContext ExecuteEntry(ScriptDefinition script,int slot,object fallback=null,object owner=null,
      string criticalHealthKey=null,float criticalMultiplier=1f){var c=new ScriptExecutionContext{Script=script,Slot=slot,Owner=owner,
      CriticalHealthKey=criticalHealthKey,CriticalMultiplier=criticalMultiplier};if(!script.Entries.TryGetValue(slot,out c.Position)){c.Status=ExecutionStatus.Returned;c.Result=fallback;return c;}return Run(c);}
  public ScriptExecutionContext Resume(ScriptExecutionContext c){if(c.Status!=ExecutionStatus.WaitingUI&&c.Status!=ExecutionStatus.WaitingTimer)throw new InvalidOperationException("Not suspended");c.Status=ExecutionStatus.Running;return Run(c);}
  ScriptExecutionContext Run(ScriptExecutionContext c){int budget=100000;try{while(c.Status==ExecutionStatus.Running){if(--budget<0)throw new InvalidDataException("Instruction budget exceeded");var n=c.Script.Instructions[c.Position];c.Position=n.End;Eval(c,n);}}catch(Exception ex){c.Status=ExecutionStatus.Faulted;c.Error=ex.ToString();trace?.Invoke("FAULT "+c.Script.Id+" slot="+c.Slot+" next="+c.Position+" "+ex);}return c;}
  object Eval(ScriptExecutionContext c,Instruction n){object result;if(n.Opcode==5||n.Opcode==6)result=n.Literal;else{var a=new object[n.Operands.Length];for(int i=0;i<a.Length;i++)a[i]=Eval(c,n.Operands[i]);trace?.Invoke(c.Script.Id+" offset="+n.Offset.ToString("X4")+" args="+ScriptValue.Json(a));result=Dispatch(c,n.Opcode,a); }trace?.Invoke(c.Script.Id+" slot="+c.Slot+" offset="+n.Offset.ToString("X4")+" op="+n.Opcode+" result="+ScriptValue.Json(result)+" status="+c.Status);return result;}
  private object ApplyCriticalDamage(ScriptExecutionContext context, string key, object next)
  {
      if (context.Slot != 27 || context.CriticalMultiplier <= 1f || float.IsNaN(context.CriticalMultiplier) || float.IsInfinity(context.CriticalMultiplier) || context.CriticalHealthKey != key || key == null ||
          !int.TryParse(State.Get(key), out int previous) || !int.TryParse(ScriptValue.Str(next), out int value) || value >= previous || previous <= 0)
          return next;
      return (int)Math.Max(0, previous - Math.Ceiling((previous - (double)value) * context.CriticalMultiplier));
  }
  private void ObserveEnemyHealth(ScriptExecutionContext context, string key)
  {
      if (context.Slot == 27 && context.CriticalHealthKey != null && context.CriticalHealthKey == key &&
          int.TryParse(State.Get(key), out int hp))
          context.ObservedEnemyHealth = Math.Max(0, hp);
  }
  object Dispatch(ScriptExecutionContext c,int op,object[] a){int I(int i)=>ScriptValue.Int(a[i]);string S(int i)=>ScriptValue.Str(a[i]);int B(bool b)=>b?1:0;switch(op){
   case 1:c.Result=a[0];c.Status=ExecutionStatus.Returned;break;
   case 2:c.Status=ExecutionStatus.Stopped;break;
   case 3:c.Position+=I(0);break;
   case 4:if(I(0)==0)c.Position+=I(1);break;
   case 7:return a;
   case 8:return B(I(0)==0);
   case 9:return State.Get(S(0));
   case 10:if(S(0).StartsWith("s_",StringComparison.Ordinal)){State.Settings[S(0)]=a.Skip(1).ToArray();State.Set(S(0),a[1]);host.Execute(c,op,a);}else
   {
       string previous = State.Get(S(0));
       State.Set(S(0), ApplyCriticalDamage(c, S(0), EnhancedEnemyHealth.PreserveEntryAssignment(State, c.Slot, S(0), a[1])));
       ObserveEnemyHealth(c, S(0));
       if (previous != State.Get(S(0)))
           State.Dirty = true;
   }break;
   case 11:case 12:{int q=unchecked(ScriptValue.Int(State.Get(S(0)))+(op==11?1:-1)*(a.Length>1?I(1):1));if(a.Length==3)q=op==11?Math.Min(q,I(2)):Math.Max(q,I(2));string previous = State.Get(S(0));
       State.Set(S(0), ApplyCriticalDamage(c, S(0), q));
       ObserveEnemyHealth(c, S(0));
       if (!State.BattleMode && previous != State.Get(S(0)))
           State.Dirty = true;break;}
   case 14:{int sum=0;foreach(var v in a)sum=unchecked(sum+ScriptValue.Int(v));return sum;}
   case 15:return B(a.Skip(1).All(v=>ScriptValue.Equal(a[0],v)));
   case 16:return B(a.All(v=>ScriptValue.Int(v)!=0));
   case 17:return B(a.Any(v=>ScriptValue.Int(v)!=0));
   case 18:return State.SelectedItem;
   case 19:return B(State.Quantity(S(0))!=0);
   case 20:return B(State.Quantity(S(0))==0);
   case 21:State.Add(S(0),a.Length>1?I(1):1);State.Dirty=true;host.Execute(c,op,a);if(a.Length<3||I(2)!=0)c.Status=ExecutionStatus.WaitingUI;break;
   case 22:host.Execute(c,op,a);c.Status=ExecutionStatus.Transition;break;
   case 13:case 37:case 55:host.Execute(c,op,a);c.Status=ExecutionStatus.WaitingUI;break;
   case 25:State.MenuResult=null;host.Execute(c,op,a);c.Status=ExecutionStatus.WaitingUI;break;
   case 26:return State.MenuResult;
   case 27:return B(ScriptValue.Equal(State.MenuResult,a[0]));
   case 29:c.WaitMilliseconds=I(0);c.Status=ExecutionStatus.WaitingTimer;break;
   case 31:return B(State.BattleMode);
   case 40:return B(I(0)>I(1));
   case 41:return B(I(0)<I(1));
   case 42:State.Remove(S(0),a.Length>1?I(1):1);break;
   case 43:return State.Quantity(S(0));
   case 44:return unchecked(I(0)-I(1));
   case 53:State.ActionKeys[S(0)]=S(1);break;
   case 54:State.ActionKeys.Remove(S(0));break;
   case 23:case 24:case 28:case 30:case 38:case 39:case 45:case 48:case 49:case 50:case 51:case 52:case 56:return host.Execute(c,op,a);
   default:throw new NotSupportedException("Opcode "+op);
  }return null;}
 }
}
