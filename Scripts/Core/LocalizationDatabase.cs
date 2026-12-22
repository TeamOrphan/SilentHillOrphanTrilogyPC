using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Globalization;
namespace SilentHillPort.Core {
 public sealed class LocalizationDatabase {
  private GameRuntimeBase profile = new Orphan1GameRuntime();
  public string[] Entries {get;private set;}
  readonly Dictionary<string,string[]> banks=new Dictionary<string,string[]>(StringComparer.Ordinal);
  public string Language=>language;
  public Func<string,string> PCKeyFormatter { get; set; }
  public Func<bool> UseGamepadOverrides { get; set; }
  public bool HasLanguage(string id)=>banks.ContainsKey(id);
  public bool SelectLanguage(string id){if(!banks.TryGetValue(id,out var entries))return false;Entries=entries;language=id;ReloadOverrides();return true;}
  string language;
  private string overrideRoot;
  private string defaultsRoot;
  private Action<string> overrideWarning;
  private Dictionary<int, string> overrides = new Dictionary<int, string>();
  private Dictionary<int, string> gamepadOverrides = new Dictionary<int, string>();
  public void ReloadOverrides()
  {
      if (overrideRoot != null) {
          overrides = StringOverrides.Load(overrideRoot, profile.IsSequel ? "sh2" : "sh", language, Entries.Length, overrideWarning, defaultsRoot);
          gamepadOverrides = StringOverrides.Load(overrideRoot, profile.IsSequel ? "sh2" : "sh", language, Entries.Length, overrideWarning, defaultsRoot, true);
      }
  }
  LocalizationDatabase(string[] entries){Entries=entries;}
  public static LocalizationDatabase Decode(byte[] bytes){var r=new BigEndianReader(bytes);var a=new string[r.U16()];for(int i=0;i<a.Length;i++)a[i]=r.Utf();if(r.Remaining!=0)throw new InvalidDataException("Trailing localization bytes");return new LocalizationDatabase(a);}
  public static string Key(int i){const string digits="0123456789abcdefghijklmnopqrstuvwxyz";string s="";do{s=digits[i%36]+s;i/=36;}while(i>0);return "$"+s;}
  public int IndexOfKey(string key)
  {
      if (string.IsNullOrEmpty(key) || key.Length < 2 || key[0] != '$')
          return -1;
      int index = 0;
      foreach (char c in key.Substring(1))
      {
          int digit = "0123456789abcdefghijklmnopqrstuvwxyz".IndexOf(char.ToLowerInvariant(c));
          if (digit < 0 || index > (int.MaxValue - digit) / 36)
              return -1;
          index = index * 36 + digit;
      }
      return index < Entries.Length ? index : -1;
  }
  public string ResolveOriginalEnglish(string key)
  {
      if (string.IsNullOrEmpty(key) || !key.StartsWith("$", StringComparison.Ordinal)) return key;
      int index = IndexOfKey(key);
      if (index < 0 || !banks.TryGetValue("en", out var english) || index >= english.Length) return null;
      return english[index];
  }
  public string Resolve(string s)
  {
      if (s == null || !s.StartsWith("$", StringComparison.Ordinal)) return s;
      int index = IndexOfKey(s);
      if (index < 0) throw new InvalidDataException("Invalid or unknown localization key " + s);
      return ResolveDisplay(index, PCKeyFormatter);
  }
  // Display-only callers can supply a renderer-aware formatter. Never mutate
  // or format original localization entries, nor store markup in interpreter state.
  public string ResolveDisplay(int index, Func<string,string> formatter)
  {
      if (index < 0 || index >= Entries.Length) return null;
      if ((UseGamepadOverrides?.Invoke() == true ? gamepadOverrides : overrides).TryGetValue(index, out var replacement))
          return formatter == null ? replacement : formatter(replacement);
      return Entries[index];
  }
  // RFC 4180 CSV; preserve original line breaks and literal text, not PC overrides.
  public static string ExportCsv(string[] entries)
  {
      var csv = new StringBuilder("index,key,text\r\n");
      for (int i = 0; i < entries.Length; i++)
      {
          csv.Append(i.ToString(CultureInfo.InvariantCulture)).Append(',').Append(Key(i)).Append(',')
              .Append('"').Append((entries[i] ?? "").Replace("\"", "\"\"")).Append('"').Append("\r\n");
      }
      return csv.ToString();
  }
  public static LocalizationDatabase LoadAndExport(string root,string language,GameRuntimeBase profile=null,string defaultsRoot=null){profile=profile??new Orphan1GameRuntime();var log=new AuditLog(root,"localization",profile);var errors=new List<string>();LocalizationDatabase selected=null;var loaded=new Dictionary<string,string[]>(StringComparer.Ordinal);var summary=new List<string>();foreach(var path in Directory.GetFiles(Path.Combine(root,profile.LanguageFolder),"*.lan").OrderBy(x=>x,StringComparer.Ordinal)){string id=Path.GetFileNameWithoutExtension(path);try{var bytes=File.ReadAllBytes(ResourceResolver.ReplacePath(root,path));var db=Decode(bytes);string hash;using(var sha=SHA256.Create())hash=BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");summary.Add(id+": "+db.Entries.Length+" entries; SHA256 "+hash);log.Write(id+".json","[\n"+string.Join(",\n",db.Entries.Select((v,i)=>"{\"index\":"+i+",\"key\":"+ScriptValue.Json(Key(i))+",\"text\":"+ScriptValue.Json(v)+"}"))+"\n]");try{File.WriteAllText(Path.Combine(log.DirectoryPath,id+".csv"),ExportCsv(db.Entries),new UTF8Encoding(true));}catch(Exception csvError){errors.Add(id+" CSV: "+csvError.Message);}loaded[id]=db.Entries;if(id==language){db.language=id;selected=db;}}catch(Exception ex){errors.Add(id+": "+ex);}}log.Write("summary.txt",string.Join("\n",summary));log.Write("errors.txt",string.Join("\n",errors));if(selected==null){if(loaded.Count==0)throw new InvalidDataException("No language banks available");var id=loaded.ContainsKey("en")?"en":loaded.Keys.OrderBy(x=>x,StringComparer.Ordinal).First();selected=new LocalizationDatabase(loaded[id]);selected.language=id;}foreach(var pair in loaded)selected.banks.Add(pair.Key,pair.Value);selected.profile=profile;
      selected.overrideRoot = root;
      selected.defaultsRoot = defaultsRoot;
      selected.overrideWarning = message => { try { File.AppendAllText(Path.Combine(log.DirectoryPath, "string_overrides_warnings.txt"), message + Environment.NewLine); } catch (IOException) { } catch (UnauthorizedAccessException) { } };
      selected.ReloadOverrides();
      return selected;}
 }
}
