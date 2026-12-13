using System;
namespace SilentHillPort.Core {
 // Gate-specific mouse adapter. Original scripts still initialize tiles, cycle
 // lights, render tile graphics and validate the final configuration.
 public sealed class GatePuzzleHandler {
  static readonly string[] Keys={"qb","qc","qd","qe"};
  readonly GameState state; readonly Action<string> log;
  public GatePuzzleHandler(GameState state,Action<string> log){this.state=state;this.log=log;}
  public int Selected=>Array.IndexOf(Keys,state.Get("q8"));
  public bool Enabled=>state.CurrentRoom=="gatePuzzle"&&ScriptValue.Int(state.Get("ok"))!=0;
  public void Reset(){state.Set("q8","q9");state.Set("qa","q9");state.Set("qg",0);}
  public bool Click(int index){
   if(!Enabled||index<0||index>=Keys.Length)return false;
   int first=Selected; string key=Keys[index];
   if(first<0){state.Set("q8",key);state.Set("qa","q9");state.Set("qg",0);}
   else if(first==index)Reset();
   else {string a=Keys[first],value=state.Get(a),other=state.Get(key);state.Set("qf",value);state.Set(a,other);state.Set(key,value);Reset();}
   state.Dirty=true;
   log?.Invoke("GATE HANDLER click="+index+" previous="+first+" selected="+Selected+" tiles="+string.Join(",",Array.ConvertAll(Keys,state.Get)));
   return true;
  }
 }
}
