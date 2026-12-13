using System;
using System.Collections.Generic;
namespace SilentHillPort.Core {
 // Headless request adapter, not a renderer or combat engine.
 public abstract class ScriptRuntimeHost : IScriptHost {
  readonly GameState state; readonly LocalizationDatabase lan; readonly Action<string> log;
  readonly List<object[]> menu=new List<object[]>(); long nextId;
  public Action<ScriptExecutionContext,int,object[]> Presentation;
  public Func<string,string> ItemName, ItemGraphic; public Action<string> Popup; public int PopupLocalizationIndex {get; private set;} = -1;
  private void ShowPopup(string key)
  {
      PopupLocalizationIndex = lan.IndexOfKey(key);
      Popup?.Invoke(Resolve(key));
  }
  public void FailItem(string key)=>ShowPopup(key=="0"?"$0":key);
  public ScriptUIRequest PendingUI {get;private set;}
  public string TransitionRoom {get;private set;}
  public object[] TransitionOperands {get;private set;}
  protected ScriptRuntimeHost(GameState state,LocalizationDatabase lan,Action<string> log){this.state=state;this.lan=lan;this.log=log;}
  protected virtual void OnTitleReset(ScriptExecutionContext context, object[] operands) { }
  public abstract bool CanSkipOpening(ScriptExecutionContext context, GameState state);
  protected abstract bool RequiresBlockingPopup(string script, string key);
  string Resolve(object v)=>lan.Resolve(ScriptValue.Str(v));
  void Request(int op,object[] a,string text=null,string speaker=null,long duration=0){
   if(PendingUI!=null)throw new InvalidOperationException("Overlapping UI request");
   PendingUI=new ScriptUIRequest{Id=++nextId,Opcode=op,Operands=a,Text=text,Speaker=speaker,DurationMilliseconds=duration};
   if (op == 13 || op == 37 || op == 55)
       PendingUI.LocalizationIndex = lan.IndexOfKey(ScriptValue.Str(a[0]));
   else if (op == 21 && a.Length > 1 && ScriptValue.Str(a[0]) == "s_popupMes")
       PendingUI.LocalizationIndex = lan.IndexOfKey(ScriptValue.Str(a[1]));
   log?.Invoke("REQUEST "+nextId+" op="+op+" text="+ScriptValue.Json(text)+" speaker="+ScriptValue.Json(speaker)+" duration="+duration);
  }
  public void RefreshLanguage(){var r=PendingUI;if(r==null)return;var a=r.Operands;switch(r.Opcode){case 13:case 37:r.Text=Resolve(a[0]);r.Speaker=a.Length>1?Resolve(a[1]):null;break;case 55:r.Text=Resolve(a[0]);break;case 21:if(r.ItemGraphic!=null){string id=ScriptValue.Str(a[0]);r.Text=string.Format(PCInterfaceLocalization.Resolve(lan.Language,"{0} received."),ItemName==null?id:ItemName(id));}else if(a.Length>1&&ScriptValue.Str(a[0])=="s_popupMes")r.Text=Resolve(a[1]);break;}}
  internal bool IsMenuChoice(object value){foreach(var a in menu)if(ScriptValue.Equal(a[1],value))return true;return false;}
  internal void ClearUI(){PendingUI=null;menu.Clear();}
  public string ConsumeTransition(){var room=TransitionRoom;TransitionRoom=null;TransitionOperands=null;return room;}
  public object Execute(ScriptExecutionContext c,int op,object[] a){
   log?.Invoke("HOST op="+op+" args="+ScriptValue.Json(a));
   switch(op){
    case 10:if(a.Length>1&&ScriptValue.Str(a[0])=="s_popupMes"){
     string key=ScriptValue.Str(a[1]);
     if(RequiresBlockingPopup(c.Script.Id,key)){
      Request(21,a,Resolve(a[1]));c.Status=ExecutionStatus.WaitingUI;
     }else ShowPopup(key);
    }return null;
    case 13:case 37:Request(op,a,Resolve(a[0]),a.Length>1?Resolve(a[1]):null);return null;
    case 21:if(a.Length<3||ScriptValue.Int(a[2])!=0){string id=ScriptValue.Str(a[0]);Request(op,a,string.Format(PCInterfaceLocalization.Resolve(lan.Language,"{0} received."),ItemName==null?id:ItemName(id)));PendingUI.ItemGraphic=ItemGraphic?.Invoke(id);}return null;
    case 22:TransitionRoom=ScriptValue.Str(a[0]);TransitionOperands=a;return null;
    case 24:menu.Add(a);return null;
    case 25:if(menu.Count==0)throw new InvalidOperationException("Empty menu");Request(op,menu.ToArray());return null;
    case 55:long duration=0;if(a.Length<3||a.Length%2==0)throw new InvalidOperationException("Invalid narrative operands");for(int i=2;i<a.Length;i+=2){int d=ScriptValue.Int(a[i]);if(d<0)throw new InvalidOperationException("Negative narrative duration");duration+=d;}Request(op,a,Resolve(a[0]),null,duration);return null;
    case 30:case 39:case 45:case 48:case 23:case 49:case 50:case 51:case 52:case 56:Presentation?.Invoke(c,op,a);log?.Invoke("PRESENTATION ONLY (not rendered)");return null;
    case 38:ClearUI();OnTitleReset(c,a);return null;
    default:throw new NotSupportedException("Runtime host opcode "+op);
   }
  }
 }
}
