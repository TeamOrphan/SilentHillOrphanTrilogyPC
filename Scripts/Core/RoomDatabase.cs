using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
namespace SilentHillPort.Core {
 public sealed class RoomObjectDefinition {
  public int Index,Type,X,Y,A,B; public object Graphic; public string Script;
  public string Json()=>"{\"index\":"+Index+",\"type\":"+Type+",\"x\":"+X+",\"y\":"+Y+",\"a\":"+A+",\"b\":"+B+",\"graphic\":"+ScriptValue.Json(Graphic)+",\"script\":"+ScriptValue.Json(Script)+"}";
 }
 public sealed class RoomDefinition {
  public string Id; public string[] Symbols; public int[][] Dependencies; public RoomObjectDefinition[] Objects;
  public string Json()=>"{\"id\":"+ScriptValue.Json(Id)+",\"symbols\":"+ScriptValue.Json(Symbols)+",\"dependencies\":["+string.Join(",",Dependencies.Select(a=>"["+string.Join(",",a)+"]"))+"],\"objects\":["+string.Join(",",Objects.Select(o=>o.Json()))+"]}";
 }
 public static class RoomDecoder {
  public static RoomDefinition Decode(string id,byte[] bytes,GameRuntimeBase profile=null){profile=profile??new Orphan1GameRuntime();var r=new BigEndianReader(bytes);var d=new RoomDefinition{Id=id,Symbols=new string[r.U8()],Dependencies=new int[3][]};
   for(int i=0;i<d.Symbols.Length;i++)d.Symbols[i]=r.Utf();
   string Symbol(int i)=>i>0&&i<=d.Symbols.Length?d.Symbols[i-1]:throw new InvalidDataException("Invalid symbol "+i);
   for(int i=0;i<3;i++){d.Dependencies[i]=new int[r.U8()*(i+1)];for(int j=0;j<d.Dependencies[i].Length;j++)d.Dependencies[i][j]=r.U8();}
   d.Objects=new RoomObjectDefinition[r.U8()];for(int i=0;i<d.Objects.Length;i++){var o=new RoomObjectDefinition{Index=i,Type=r.U8(),X=unchecked((short)r.U16()),Y=unchecked((short)r.U16()),A=0,B=0};
    if (profile.IsSequel && o.Type != 1)
    {
        o.A = unchecked((short)r.U16());
        o.B = unchecked((short)r.U16());
    }
    else
    {
        o.A = r.U8();
        o.B = r.U8();
    }
    if(o.Type==1){if(o.B==1)o.Graphic=Symbol(r.U8());else if(o.B==2)o.Graphic=r.U16();else if(o.B!=0)throw new InvalidDataException("Unknown graphic encoding");}else if(o.Type!=2&&o.Type!=4&&!(profile.IsSequel&&o.Type>=3&&o.Type<=6))throw new InvalidDataException("Unsupported room object type "+o.Type);
    int s=r.U8();o.Script=s==0?null:Symbol(s);d.Objects[i]=o;}
   if(r.Remaining!=0)throw new InvalidDataException("Trailing room bytes");return d;
  }
 }
 public sealed class RoomDatabase {
  public readonly Dictionary<string,RoomDefinition> Rooms=new Dictionary<string,RoomDefinition>(StringComparer.Ordinal);
  public static RoomDatabase Load(string root,ScriptDatabase scripts,GameRuntimeBase profile=null){profile=profile??new Orphan1GameRuntime();var db=new RoomDatabase();var log=new AuditLog(root,"rooms",profile);var errors=new List<string>();var manifest=new List<string>{"file,bytes,sha256"};int refs=0,objects=0;foreach(var p in Directory.GetFiles(Path.Combine(root,profile.ResourceFolder,"rom"),"*.bin").OrderBy(x=>x,StringComparer.Ordinal)){try{var bytes=File.ReadAllBytes(ResourceResolver.ReplacePath(root,p));using(var sha=System.Security.Cryptography.SHA256.Create())manifest.Add(Path.GetFileName(p)+","+bytes.Length+","+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-",""));var d=RoomDecoder.Decode(Path.GetFileNameWithoutExtension(p),bytes,profile);db.Rooms.Add(d.Id,d);objects+=d.Objects.Length;foreach(var o in d.Objects)if(o.Script!=null){refs++;if(!scripts.Scripts.ContainsKey(o.Script))errors.Add(d.Id+":"+o.Index+" missing script "+o.Script);}}catch(Exception e){errors.Add(p+": "+e);}}
   log.Write("database.json","[\n"+string.Join(",\n",db.Rooms.Values.Select(d=>d.Json()))+"\n]");log.Write("source_manifest.csv",string.Join("\n",manifest));log.Write("errors.txt",string.Join("\n",errors));string summary=$"Rooms: {db.Rooms.Count}\nObjects: {objects}\nScript references: {refs}\nErrors: {errors.Count}";bool pass=errors.Count==0&&(profile.IsSequel ? db.Rooms.Count==39&&objects==1083&&refs==579 : db.Rooms.Count==112&&objects==1053&&refs==770);log.Write("summary.txt",(pass?"PASS":"FAIL")+"\n"+summary);if(!pass)throw new InvalidDataException(summary);return db;
  }
 }
}
