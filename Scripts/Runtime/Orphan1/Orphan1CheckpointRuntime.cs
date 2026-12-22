using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using SilentHillPort.Core;
namespace SilentHillPort.Unity {
 public sealed class Orphan1CheckpointRuntime : CheckpointStore {
  [Serializable] public class Pair { public string key,value; }
  [Serializable] public class Item { public string key; public int count; }
  [Serializable] public class Value { public bool integer; public int number; public string text; }
  [Serializable] public class Setting { public string key; public Value[] values; }
  [Serializable] public class Save { public int version; public string room,source; public Pair[] variables,keys; public Item[] items; public Setting[] settings; public string[] history; }
  readonly string path; readonly RoomDatabase rooms; readonly ScriptDatabase scripts;
  public Orphan1CheckpointRuntime(string path,RoomDatabase rooms,ScriptDatabase scripts){this.path=path;this.rooms=rooms;this.scripts=scripts;}
  public override bool Exists=>File.Exists(path)||File.Exists(path+".bak");
  private Save Read(){Exception error=null;foreach(string candidate in new[]{path,path+".bak"}){if(!File.Exists(candidate))continue;try{var save=JsonUtility.FromJson<Save>(File.ReadAllText(candidate));Validate(save);return save;}catch(Exception ex){error=ex;}}throw new InvalidDataException("No readable checkpoint",error);}
  public override bool HasValidCheckpoint(){try{Read();return true;}catch(Exception){return false;}}
  public override bool TryPreview(out string characterKey,out string room){characterKey=room=null;try{var s=Read();characterKey=s.variables.FirstOrDefault(x=>x.key=="m5")?.value;room=s.room;return true;}catch(Exception){return false;}}
  public override void Write(RoomRuntime r,ScriptExecutionContext c){
   string destination; bool push=true;
   switch(c.Script.Id){case "9j":destination="p";break;case "bi":destination="1h";break;case "do":destination="1w";break;case "80":destination="2d";break;case "2e":push=false;destination=r.State.Get("m5")=="$1"?"moon_intro":r.State.Get("m5")=="$8"?"karen_intro":throw new InvalidDataException("Unknown scenario checkpoint");break;default:throw new InvalidDataException("Unknown checkpoint script");}
   var history=new List<string>(r.History);if(push&&(history.Count==0||history[history.Count-1]!=r.RoomId))history.Add(r.RoomId);
   var s=new Save{version=1,room=destination,source=c.Script.Id,history=history.ToArray(),variables=r.State.Variables.Select(x=>new Pair{key=x.Key,value=x.Key=="o9"&&c.Script.Id!="80"?"0":x.Value}).ToArray(),keys=r.State.ActionKeys.Select(x=>new Pair{key=x.Key,value=x.Value}).ToArray(),items=r.State.Inventory.Select(x=>new Item{key=x.Key,count=x.Value}).ToArray(),settings=r.State.Settings.Select(x=>new Setting{key=x.Key,values=x.Value.Select(v=>v is int i?new Value{integer=true,number=i}:new Value{text=ScriptValue.Str(v)}).ToArray()}).ToArray()};
   Validate(s);Directory.CreateDirectory(Path.GetDirectoryName(path));string tmp=path+".tmp";File.WriteAllText(tmp,JsonUtility.ToJson(s,true));if(File.Exists(path))File.Replace(tmp,path,path+".bak");else File.Move(tmp,path);
  }
  void Validate(Save s){if(s==null||s.version!=1||s.room==null||!rooms.Rooms.ContainsKey(s.room)||s.history==null||s.history.Any(x=>x==null||!rooms.Rooms.ContainsKey(x))||s.variables==null||s.keys==null||s.items==null||s.settings==null)throw new InvalidDataException("Invalid checkpoint structure");
   if(!s.variables.Any(x=>x!=null&&x.key=="m1"&&x.value=="1")||!s.variables.Any(x=>x!=null&&x.key=="m5"&&(x.value=="$1"||x.value=="$8"||x.value=="$24")))throw new InvalidDataException("Missing scenario state");
   CheckKeys(s.variables.Select(x=>x.key));CheckKeys(s.keys.Select(x=>x.key));CheckKeys(s.items.Select(x=>x.key));CheckKeys(s.settings.Select(x=>x.key));if(s.variables.Any(x=>x.value==null)||s.keys.Any(x=>!scripts.Scripts.ContainsKey(x.value))||s.items.Any(x=>x.count<=0||!scripts.Scripts.ContainsKey(x.key))||s.settings.Any(x=>x.values==null||x.values.Any(v=>v==null||(!v.integer&&v.text==null))))throw new InvalidDataException("Invalid checkpoint values");
  }
  static void CheckKeys(IEnumerable<string> keys){var a=keys.ToArray();if(a.Any(string.IsNullOrEmpty)||a.Distinct(StringComparer.Ordinal).Count()!=a.Length)throw new InvalidDataException("Invalid or duplicate checkpoint keys");}
  public override void Restore(RoomRuntime r){Save s=Read();foreach(var x in s.variables)r.State.Set(x.key,x.value);foreach(var x in s.keys)r.State.ActionKeys.Add(x.key,x.value);foreach(var x in s.items)r.State.Add(x.key,x.count);foreach(var x in s.settings)r.State.Settings.Add(x.key,x.values.Select(v=>v.integer?(object)v.number:v.text).ToArray());r.History.AddRange(s.history);r.Load(s.room);}
 }
}
