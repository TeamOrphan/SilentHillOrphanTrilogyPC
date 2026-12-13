using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
namespace SilentHillPort.Core {
 public static class ScriptValue {
  public static int Int(object v) { if(v==null)return 0; if(v is int i)return i; if(v is string s && int.TryParse(s,NumberStyles.AllowLeadingSign,CultureInfo.InvariantCulture,out i))return i; return 1; }
  public static string Str(object v) => v is int i ? i.ToString(CultureInfo.InvariantCulture) : (string)v;
  public static bool Equal(object a,object b) => a is int && b is string || a is string && b is int ? Str(a)==Str(b) : object.Equals(a,b);
  public static string Json(object v) { if(v==null)return "null"; if(v is int i)return Str(i); if(v is object[] a)return "["+string.Join(",",a.Select(Json))+"]"; return AuditLog.JsonString(Str(v)); }
 }
 public sealed class GameState {
  readonly Dictionary<string,string> vars=new Dictionary<string,string>(StringComparer.Ordinal);
  readonly Dictionary<string,int> inventory=new Dictionary<string,int>(StringComparer.Ordinal);
  public readonly Dictionary<string,object[]> Settings=new Dictionary<string,object[]>(StringComparer.Ordinal);
  public readonly Dictionary<string,string> ActionKeys=new Dictionary<string,string>(StringComparer.Ordinal);
  public IReadOnlyDictionary<string,string> Variables=>vars;
  public IReadOnlyDictionary<string,int> Inventory=>inventory;
  public Action<string,int> ItemAdded;
  public Action<string,int> ItemRemoved;
  public string SelectedItem, CurrentRoom;
  public object MenuResult;
  public bool BattleMode, Dirty;
  public string Get(string key)=>vars.TryGetValue(key,out var v)?v:"0";
  public void Set(string key,object v){vars[key]=ScriptValue.Str(v);}
  public int Quantity(string id)=>inventory.TryGetValue(id,out var n)?n:0;
  public void Add(string id,int n){int q=unchecked(Quantity(id)+n);if(q>0){inventory[id]=q;if(n>0)ItemAdded?.Invoke(id,n);}}
  public void Remove(string id, int n)
  {
      int previous = Quantity(id);
      int remaining = unchecked(previous - n);
      if (remaining <= 0)
          inventory.Remove(id);
      else
          inventory[id] = remaining;

      int removed = previous - Math.Max(0, remaining);
      if (removed > 0)
          ItemRemoved?.Invoke(id, removed);
  }
  public string Snapshot()=>"{\"room\":"+ScriptValue.Json(CurrentRoom)+",\"variables\":{"+string.Join(",",vars.OrderBy(x=>x.Key).Select(x=>ScriptValue.Json(x.Key)+":"+ScriptValue.Json(x.Value)))+"},\"inventory\":{"+string.Join(",",inventory.OrderBy(x=>x.Key).Select(x=>ScriptValue.Json(x.Key)+":"+ScriptValue.Json(x.Value)))+"},\"settings\":{"+string.Join(",",Settings.OrderBy(x=>x.Key).Select(x=>ScriptValue.Json(x.Key)+":"+ScriptValue.Json(x.Value)))+"},\"actionKeys\":{"+string.Join(",",ActionKeys.OrderBy(x=>x.Key).Select(x=>ScriptValue.Json(x.Key)+":"+ScriptValue.Json(x.Value)))+"}}";
 }
}
