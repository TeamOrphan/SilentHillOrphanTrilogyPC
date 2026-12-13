using System;
using System.IO;
using System.Collections;
using UnityEngine.Networking;
using System.Collections.Generic;
using UnityEngine;
using MeltySynth;
using SilentHillPort.Core;

namespace SilentHillPort.Unity {
 public sealed class GameAudio : MonoBehaviour {
  const int Rate=44100, Block=512, MaxSeconds=180;
  readonly Dictionary<string,AudioClip> clips=new Dictionary<string,AudioClip>(StringComparer.Ordinal);
  AudioSource source, chime, music, ambience, effects;
  private AudioSource uiEffects, voice;
  public float VoiceVolume = 1;
  public bool VoiceEnabled = true;
  private int voiceTicket;
  private readonly HashSet<string> observedHooks = new HashSet<string>(StringComparer.Ordinal);
  private readonly HashSet<string> pendingObservedHooks = new HashSet<string>(StringComparer.Ordinal);
  private void FlushObservedHooks()
  {
      if (pendingObservedHooks.Count == 0) return;
      try { AudioHookRegistry.RecordObserved(rootPath, resourceFolder, pendingObservedHooks); pendingObservedHooks.Clear(); }
      catch (Exception ex) { log?.Invoke("AUDIO observed hook write: " + ex.Message); }
  }
  private float musicGain = 1, ambienceGain = 1, voiceGain = 1, nativeGain = 1, sourceGain = 1, chimeGain = 1;
  public void ReloadMappings() { FlushObservedHooks(); rejectedSamples.Clear(); mappings = new AudioMappingDatabase(rootPath, log, resourceFolder ?? "shared"); }
  private AudioSource preview;
  private int previewTicket;
  private float previewGain;
  public void StopPreview() { previewTicket++; if (preview != null) preview.Stop(); }
  public void PreviewReplacement(string directory, AudioMapEntry entry, float volume)
  {
      StopPreview();
      int ticket = previewTicket;
      previewGain = volume;
      if (preview == null) preview = NewSource();
      var paths = new List<AudioSampleCandidate>();
      foreach (string raw in entry.Files.Split(','))
      {
          string relative = raw.Trim().Replace('\\', '/');
          if (!AudioMappingDatabase.SafePath(relative)) continue;
          paths.Add(new AudioSampleCandidate(Path.GetFullPath(Path.Combine(directory, relative)), volume));
      }
      for (int i = paths.Count-1; i>0; i--)
      { int j=UnityEngine.Random.Range(0,i+1); var temp=paths[i]; paths[i]=paths[j]; paths[j]=temp; }
      StartCoroutine(LoadCandidates(paths, (clip, gain) =>
      {
          if (clip == null || ticket != previewTicket) return;
          preview.clip = clip;
          preview.volume = previewGain;
          preview.Play();
      }));
  }
  public void SetPreviewVolume(float gain) { previewGain = Mathf.Clamp01(gain); if (preview != null) preview.volume = previewGain; }
  private GameRuntimeBase profile;
  private string resourceFolder, midiRelative;
  private AudioSource native;
  private int nativeTicket, worldTicket;
  private bool nativeMusic, nativeAmbience;
  private string nativeId;
  private AudioMappingDatabase mappings; string rootPath, world; int epoch, serial; private bool replacementPreference = true;
  private int AudioGame => resourceFolder == "sh3" ? 2 : profile != null && profile.IsSequel ? 1 : 0;
  public bool ReplacementPreference => replacementPreference;
  public bool Replacements
  {
      get => replacementPreference && (launcherOnly || TrilogyPreferences.EnhancedAudio(AudioGame));
      set => replacementPreference = value;
  }
   public float MusicVolume=1, EffectsVolume=1, AmbienceVolume=1; readonly List<AudioSource> fading=new List<AudioSource>(); const float FadeSeconds=0.18f; SoundFont font; string midiDirectory; Action<string> log; int remaining; bool paused;
  public void Initialize(string root,Action<string> logger,GameRuntimeBase profile=null){
   this.profile=profile??new Orphan1GameRuntime();
   InitializeBackend(root, logger, this.profile.ResourceFolder, "sfx/mid");
  }

  public void InitializeOrphan3(string root, Action<string> logger)
  {
      InitializeBackend(root, logger, "sh3", "volumes/01");
      native = NewSource();
  }

  private void InitializeBackend(string root, Action<string> logger, string folder, string midiFolder)
  {
   resourceFolder = folder;
   midiRelative = midiFolder;
   rootPath=root; log=logger; mappings=new AudioMappingDatabase(root,logger,folder); voice=NewSource(); music=NewSource(); ambience=NewSource(); effects=NewSource(); uiEffects=NewSource(); source=gameObject.AddComponent<AudioSource>(); source.playOnAwake=false; source.spatialBlend=0;
   chime=gameObject.AddComponent<AudioSource>(); chime.playOnAwake=false; chime.spatialBlend=0;
   midiDirectory=Path.Combine(root,folder,midiFolder);
   font = TrilogySoundFont.Load(log);
  }
  private bool launcherOnly;

  public void InitializeLauncher(string root, Action<string> logger)
  {
      launcherOnly = true;
      rootPath = root;
      log = logger;
      mappings = new AudioMappingDatabase(root, logger, "shared");
      uiEffects = NewSource();
  }

  // Future mod resolver can return a sampled-audio clip before this MIDI fallback.
  AudioClip Resolve(string id){
   string cacheKey=(Replacements?"override:":"original:")+id;
   if(clips.TryGetValue(cacheKey,out var cached))return cached;
   if(font==null)throw new InvalidOperationException("SoundFont unavailable");
   if(string.IsNullOrEmpty(id)||Path.GetFileName(id)!=id||id=="."||id=="..")throw new InvalidDataException("Invalid audio identifier");
   string relative=Path.Combine(resourceFolder,midiRelative,id+".mid");
   string path=Replacements?ResourceResolver.Resolve(rootPath,relative):Path.Combine(rootPath,relative);
   MidiFile midi;
   try { midi = new MidiFile(path); }
   catch (Exception ex) when (path != Path.Combine(rootPath,relative))
   {
       log?.Invoke("AUDIO MIDI override rejected: " + path + " " + ex.Message);
       midi = new MidiFile(Path.Combine(rootPath,relative));
   }
   var synth=new Synthesizer(font,Rate);
   var seq=new MidiFileSequencer(synth); seq.Play(midi,false);
   var left=new float[Block]; var right=new float[Block]; var pcm=new List<float>();
   while(!seq.EndOfSequence){
    if(pcm.Count>=Rate*MaxSeconds*2)throw new InvalidDataException("MIDI exceeds synthesis limit");
    seq.Render(left,right);
    for(int i=0;i<Block;i++){pcm.Add(left[i]);pcm.Add(right[i]);}
   }
   if(pcm.Count==0)throw new InvalidDataException("Empty MIDI sequence");
   var clip=AudioClip.Create(id,pcm.Count/2,2,Rate,false);
   if(!clip.SetData(pcm.ToArray(),0)){Destroy(clip);throw new InvalidOperationException("AudioClip.SetData failed");}
   clips.Add(cacheKey,clip); log?.Invoke("AUDIO synthesized in memory "+id+" seconds="+clip.length); return clip;
  }
  AudioSource NewSource(){var a=gameObject.AddComponent<AudioSource>();a.playOnAwake=false;a.spatialBlend=0;return a;}
  readonly Dictionary<string,AudioClip> samples=new Dictionary<string,AudioClip>();
  readonly HashSet<string> loadingSamples=new HashSet<string>(StringComparer.Ordinal);
  readonly HashSet<string> rejectedSamples=new HashSet<string>(StringComparer.Ordinal);
  // Reject obvious format mismatches before handing bytes to Unity/FMOD.
  static bool ValidSampleHeader(string path,string ext){
   try{using(var f=File.OpenRead(path)){
    if(f.Length<12)return false;
    var h=new byte[12];if(f.Read(h,0,h.Length)!=h.Length)return false;
    if(ext=="ogg")return h[0]==79&&h[1]==103&&h[2]==103&&h[3]==83;
    if(ext=="wav")return h[0]==82&&h[1]==73&&h[2]==70&&h[3]==70&&h[8]==87&&h[9]==65&&h[10]==86&&h[11]==69;
    return (h[0]==73&&h[1]==68&&h[2]==51)||(h[0]==255&&(h[1]&224)==224);
   }}catch(IOException){return false;}catch(UnauthorizedAccessException){return false;}
  }
  IEnumerator FindSample(string[] hooks, Action<AudioClip, float> done)
  {
      if (!launcherOnly) foreach (string hook in hooks)
          if (AudioHookRegistry.ValidKey(hook) && observedHooks.Add(hook)) pendingObservedHooks.Add(hook);
      if (pendingObservedHooks.Count >= 64) FlushObservedHooks();
      if (Replacements) log?.Invoke("AUDIO request " + string.Join(" -> ", hooks));
      if (!Replacements) { done(null, 1f); yield break; }
      yield return LoadCandidates(mappings.SampleCandidates(hooks), (clip, gain) =>
      {
          if (clip == null) log?.Invoke("AUDIO no sampled replacement: " + string.Join(" -> ", hooks));
          done(clip, gain);
      });
  }
  IEnumerator LoadCandidates(IEnumerable<AudioSampleCandidate> candidates, Action<AudioClip, float> done)
  {
   foreach (var candidate in candidates) {
     string path = candidate.Path;
     string ext=Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
     if(!File.Exists(path)||rejectedSamples.Contains(path))continue;
     while(loadingSamples.Contains(path))yield return null;
     if(rejectedSamples.Contains(path))continue;
     if(samples.TryGetValue(path,out var cached)){log?.Invoke("AUDIO cached replacement: " + path);done(cached, candidate.Volume);yield break;}
     if(!ValidSampleHeader(path,ext)){rejectedSamples.Add(path);log?.Invoke("AUDIO invalid replacement header: "+path);continue;}
     var type=ext=="ogg"?AudioType.OGGVORBIS:ext=="wav"?AudioType.WAV:AudioType.MPEG;
     var uri=new Uri(Path.GetFullPath(path));if(!uri.IsFile||uri.IsUnc)continue;
     loadingSamples.Add(path);
     using(var req=UnityWebRequestMultimedia.GetAudioClip(uri.AbsoluteUri,type)){
      var handler=(DownloadHandlerAudioClip)req.downloadHandler;handler.streamAudio=false;handler.compressed=false;
      yield return req.SendWebRequest();
      AudioClip clip=null;
      if(req.result==UnityWebRequest.Result.Success&&!rejectedSamples.Contains(path)){
       try{clip=handler.audioClip;}catch(Exception ex){log?.Invoke("AUDIO decode exception "+path+": "+ex.Message);}
      }
      // A completed file request does not guarantee that Unity has finished decoding.
      if(clip!=null){
       if(clip.loadState==AudioDataLoadState.Unloaded)clip.LoadAudioData();
       float deadline=Time.realtimeSinceStartup+30f;
       while((clip.loadState==AudioDataLoadState.Loading||clip.loadState==AudioDataLoadState.Unloaded)&&Time.realtimeSinceStartup<deadline)yield return null;
      }
      loadingSamples.Remove(path);
      if(clip!=null&&clip.loadState==AudioDataLoadState.Loaded&&clip.samples>0&&clip.channels>0){
       if(samples.TryGetValue(path,out var existing)){if(clip!=existing)Destroy(clip);clip=existing;}else samples[path]=clip;
       log?.Invoke("AUDIO replacement loaded: "+path+" seconds="+clip.length);done(clip, candidate.Volume);yield break;
      }
      if(clip!=null)Destroy(clip);
      if(rejectedSamples.Add(path))log?.Invoke("AUDIO replacement decode failed: "+path+" ("+req.error+")");
     }
   }
   done(null, 1f);
  }
  /// <summary>UI sounds remain available while gameplay audio is paused.</summary>
  public void UIHook(params string[] hooks)
  {
      if (!Replacements || uiEffects == null)
          return;

      if (hooks.Length == 1 && (hooks[0] == "ui.back" || hooks[0] == "ui.map"))
          hooks = new[] { hooks[0], "ui.select" };
      int requestEpoch = epoch;
      StartCoroutine(FindSample(hooks, (clip, gain) =>
      {
          if (clip != null && requestEpoch == epoch && Replacements)
          {
              uiEffects.volume = EffectsVolume;
              uiEffects.PlayOneShot(clip, gain);
          }
      }));
  }

  public void StopVoice()
  {
      voiceTicket++;
      if (voice != null)
      {
          voice.Stop();
          voice.clip = null;
      }
  }

  public void LocalizationAudio(string language, int line, bool document = false)
  {
      StopVoice();
      if (!Replacements || line < 0)
          return;

      string index = line.ToString(System.Globalization.CultureInfo.InvariantCulture);
      Hook("sound." + index);
      if (!VoiceEnabled)
          return;

      int ticket = voiceTicket;
      int requestEpoch = epoch;
      string[] hooks = document
          ? new[] { "doc.voice." + language + "." + index, "doc.voice." + index, "voice." + language + "." + index, "voice." + index }
          : new[] { "voice." + language + "." + index, "voice." + index };
      StartCoroutine(FindSample(hooks, (clip, gain) =>
      {
          if (clip == null || ticket != voiceTicket || requestEpoch != epoch || !VoiceEnabled || !Replacements)
              return;

          voice.clip = clip;
          voiceGain = gain;
          voice.volume = VoiceVolume * voiceGain;
          voice.Play();
          if (paused)
              voice.Pause();
      }));
  }

  public void Hook(params string[] hooks){if(!Replacements||effects==null)return;int e=epoch;StartCoroutine(FindSample(hooks,(c,gain)=>{if(c!=null&&e==epoch&&!paused&&Replacements){effects.volume=EffectsVolume;effects.PlayOneShot(c, gain);}}));}
  public void PreloadMusic(){if(!Replacements)return;foreach(var key in new[]{"menu","normal","otherworld"})StartCoroutine(FindSample(new[]{"music."+key},(c,gain)=>{}));}
  bool musicPending;
  AudioSource originalSting;
  private string legacyMainCueId, legacyPendingCueId;

  private static bool IsOrphan1OtherworldCue(string id)
  {
      return id == "ly" || id == "sh_bgmusic";
  }

  private void LeaveOrphan1Otherworld()
  {
      // The native Ben portal has one return branch without opcode 49.
      // Cancel only the known Otherworld-only cues, not puzzle chimes or
      // unrelated audio requested by the destination's entry callbacks.
      if (IsOrphan1OtherworldCue(legacyPendingCueId))
      {
          serial++;
          legacyPendingCueId = null;
      }
      if (IsOrphan1OtherworldCue(legacyMainCueId))
      {
          FadeMain();
          log?.Invoke("AUDIO cleared previous Otherworld cue");
      }
  }
  static bool IsMusicSting(string id){return string.Equals(id,"lr",StringComparison.OrdinalIgnoreCase)||string.Equals(id,"sh_bgmusic",StringComparison.OrdinalIgnoreCase);}
  bool BackgroundActive(){return music!=null&&music.clip!=null&&(music.isPlaying||paused);}
  IEnumerator StingFallback(ScriptExecutionContext context,int op,object[] args,int e,int ticket){
   while(musicPending&&e==epoch&&ticket==serial)yield return null;
   if(e!=epoch||ticket!=serial)yield break;
   legacyPendingCueId = null;
   if(BackgroundActive()){log?.Invoke("AUDIO original music sting suppressed: "+ScriptValue.Str(args[0]));yield break;}
   Original(context,op,args);
  }
  public void World(string key, string fallbackMusic = null)
  {
      if (world == key) return;
      if (profile != null && !profile.IsSequel && key == WorldPresentationState.Normal)
          LeaveOrphan1Otherworld();
      world = key;
      log?.Invoke("AUDIO world selected: " + key);
      int ticket = ++worldTicket;
      music.Stop(); music.clip = null;
      ambience.Stop(); ambience.clip = null;
      musicPending = key != null && Replacements;
      if (key == null) return;
      int e = epoch;
      foreach (var channel in new[] { music, ambience })
      {
          var a = channel;
          string prefix = a == music ? "music." : "ambience.";
          var keys = a == music && fallbackMusic != null
              ? new[] { prefix + key, fallbackMusic }
              : new[] { prefix + key };
          StartCoroutine(FindSample(keys, (c, gain) =>
          {
              if (e != epoch || ticket != worldTicket || world != key) return;
              bool original = false;
              if (a == music)
              {
                  musicPending = false;
                  if (c == null && fallbackMusic != null)
                  {
                      try { c = Resolve(fallbackMusic); original = true; }
                      catch (Exception ex) { log?.Invoke("AUDIO title MIDI failed: " + ex.Message); }
                  }
              }
              if (c == null) return;
              if (a == music && originalSting != null) { originalSting.Stop(); originalSting = null; }
              if (a == music) { musicGain = gain; a.volume = MusicVolume * gain; }
              else { ambienceGain = gain; a.volume = AmbienceVolume * gain; }
              a.clip = c;
              a.loop = !original;
              a.Play();
              log?.Invoke("AUDIO world playback: " + prefix + key);
              if (paused) a.Pause();
          }));
      }
  }

  // SH3 native cues share one playback owner, as on the handset. A mapped
  // sample replaces the cue rather than layering another sound over its MIDI.
  public void NativeCue(string id, bool loop, bool musicChannel, params string[] hooks)
  {
      if (native == null) return;
      int ticket = ++nativeTicket, e = epoch;
      nativeId = id;
      native.Stop(); native.clip = null;
      var keys = new List<string>(hooks) { id };
      StartCoroutine(FindSample(keys.ToArray(), (clip, gain) =>
      {
          if (e != epoch || ticket != nativeTicket || native == null) return;
          if (clip == null)
          {
              try { clip = Resolve(id); }
              catch (Exception ex) { log?.Invoke("AUDIO native MIDI failed " + id + ": " + ex.Message); return; }
          }
          nativeMusic = musicChannel;
          nativeAmbience = id == "01000237";
          nativeGain = gain;
          native.volume = (nativeMusic ? MusicVolume : nativeAmbience ? AmbienceVolume : EffectsVolume) * nativeGain;
          native.clip = clip;
          native.loop = loop;
          native.Play();
          if (paused) native.Pause();
          log?.Invoke("AUDIO native cue " + id + " loop=" + loop);
      }));
  }

  public void StopNativeCue(string expectedId = null)
  {
      if (expectedId != null && nativeId != expectedId) return;
      nativeId = null;
      nativeTicket++;
      if (native != null) { native.Stop(); native.clip = null; }
  }
  public void Handle(ScriptExecutionContext context, int op, object[] args)
  {
      if (op == 49)
      {
          serial++;
          legacyPendingCueId = null;
          effects.Stop();
          Original(context, op, args);
          return;
      }
      if (op != 23 && op != 57) return;
      string id = ScriptValue.Str(args[0]);
      int e = epoch, ticket = op == 23 ? ++serial : serial;
      if (op == 23) legacyPendingCueId = id;
      if (!Replacements)
      {
          if (op == 23) legacyPendingCueId = null;
          Original(context, op, args);
          return;
      }
      string[] keys = op == 57
          ? new[] { profile.IsSequel && id == "sh_hit" ? "combat.pipe.swing" : "combat.gunshot", id }
          : IsMusicSting(id) ? new[] { "music.sting." + id, id } : new[] { id };
      StartCoroutine(FindSample(keys, (clip, gain) =>
      {
          if (e != epoch || (op == 23 && ticket != serial)) return;
          if (clip == null)
          {
              if (op == 23 && IsMusicSting(id))
                  StartCoroutine(StingFallback(context, op, args, e, ticket));
              else
              {
                  if (op == 23) legacyPendingCueId = null;
                  Original(context, op, args);
              }
              return;
          }
          if (op == 57)
          {
              if (!paused) effects.PlayOneShot(clip, gain);
              return;
          }
          legacyPendingCueId = null;
          FadeMain();
          var channel = IsClockChime(context, id) ? chime : source;
          channel.Stop();
          if (channel == source)
          {
              sourceGain = gain;
              legacyMainCueId = id;
          }
          else chimeGain = gain;
          channel.volume = EffectsVolume * gain;
          channel.clip = clip;
          int loops = args.Length > 1 ? ScriptValue.Int(args[1]) : 1;
          channel.loop = channel == source && loops == -1;
          remaining = channel == source ? Math.Max(0, loops - 1) : 0;
          channel.Play();
          if (paused) channel.Pause();
      }));
  }
  // Only clock success callbacks receive protected playback; room-entry lv remains ordinary audio.
  bool IsClockChime(ScriptExecutionContext context,string id){
   if(profile.IsSequel||id!="lv"||context==null||context.Slot!=32)return false;
   string script=context.Script.Id;
   return script=="4b"||script=="gn"||script=="gv";
  }
  void Original(ScriptExecutionContext context,int op,object[] args){
   if(op==57){try{effects.PlayOneShot(Resolve(ScriptValue.Str(args[0])));}catch(Exception ex){log?.Invoke("COMBAT AUDIO failed "+ex.Message);}return;}
   if(op==49){FadeMain();if(chime!=null&&chime.isPlaying){fading.Add(chime);chime=gameObject.AddComponent<AudioSource>();chime.playOnAwake=false;chime.spatialBlend=0;}log?.Invoke("AUDIO stop (all channels)");return;} if(op!=23)return;
   string id=ScriptValue.Str(args[0]); int loops=args.Length>1?ScriptValue.Int(args[1]):1;
   bool protect=IsClockChime(context,id);
   FadeMain(); // Let the previous sound decay independently.
   try {
    var clip=Resolve(id);
    if(protect){chimeGain=1;chime.Stop();chime.clip=clip;chime.volume=1;chime.loop=false;chime.Play();if(paused)chime.Pause();}
    else {legacyMainCueId=id;sourceGain=1;source.clip=clip;source.loop=loops==-1;remaining=Math.Max(0,loops-1);source.Play();if(paused)source.Pause();}
    if(IsMusicSting(id))originalSting=source;
    log?.Invoke("AUDIO play "+id+" loops="+loops+" channel="+(protect?"protected-clock":"main")+" script="+context?.Script.Id+" slot="+context?.Slot);
   }
   catch(Exception ex){StopMain();log?.Invoke("AUDIO failed "+id+": "+ex.Message);Debug.LogWarning("MIDI "+id+": "+ex.Message);}
  }
  void FadeMain(){legacyMainCueId=null;if(source==null)return;if(source.isPlaying){fading.Add(source);source=gameObject.AddComponent<AudioSource>();source.playOnAwake=false;source.spatialBlend=0;}else source.Stop();source.clip=null;source.volume=1;sourceGain=1;remaining=0;}
  private AudioSource radio;
  private AudioClip proceduralRadio;
  private bool radioRequested;
  private int radioTicket;
  private float radioGain = 1f;
  private float radioEnvelope;

  public void CombatRadio(bool encounter)
  {
      if (launcherOnly || music == null) return;
      bool requested = encounter && TrilogyPreferences.EnhancedAudio(AudioGame) && AtmosphereOptions.RadioEnabled(AudioGame);
      if (requested == radioRequested) return;
      radioRequested = requested;
      int ticket = ++radioTicket;
      if (!requested)
      {
          Hook("combat.radio.stop");
          return;
      }
      Hook("combat.radio.start");
      if (radio == null) radio = NewSource();
      if (radio.isPlaying && radio.clip != null) return;
      radio.loop = true;
      radioEnvelope = 0f;
      StartCoroutine(FindSample(new[] { "combat.radio.static" }, (clip, gain) =>
      {
          if (ticket != radioTicket || !radioRequested) return;
          if (clip == null)
          {
              if (proceduralRadio == null) proceduralRadio = MakeRadioStatic();
              clip = proceduralRadio;
              gain = 1f;
          }
          radioGain = gain;
          radio.clip = clip;
          radio.volume = 0f;
          radio.Play();
          if (paused) radio.Pause();
      }));
  }

  private static AudioClip MakeRadioStatic()
  {
      const int rate = 22050, seconds = 8;
      var random = new System.Random(73193);
      var samples = new float[rate * seconds];
      float slow = 0f, fast = 0f, burst = 0f;
      for (int i = 0; i < samples.Length; i++)
      {
          float white = (float)(random.NextDouble() * 2 - 1);
          slow += .025f * (white - slow);
          fast += .42f * (white - fast);
          if (random.NextDouble() < .0007) burst = .6f;
          burst *= .995f;
          float flutter = .62f + .18f * Mathf.Sin(i * 2f * Mathf.PI * 9f / rate);
          samples[i] = Mathf.Clamp((fast - slow) * (flutter + burst), -.9f, .9f);
      }
      // Match the loop seam without a long audible gap.
      for (int i = 0; i < 128; i++)
      {
          float mix = i / 127f;
          samples[i] = Mathf.Lerp(samples[samples.Length - 128 + i], samples[i], mix);
      }
      var clip = AudioClip.Create("Original procedural radio static", samples.Length, 1, rate, false);
      clip.SetData(samples, 0);
      return clip;
  }

  private void UpdateRadio()
  {
      if (radio == null || paused) return;
      radioEnvelope = Mathf.MoveTowards(radioEnvelope, radioRequested ? 1f : 0f,
          Time.unscaledDeltaTime / (radioRequested ? .25f : .5f));
      radio.volume = radioEnvelope * radioGain * AmbienceVolume * AtmosphereOptions.RadioVolume(AudioGame);
      if (!radioRequested && radioEnvelope <= 0f) { radio.Stop(); radio.clip = null; }
  }

  private void StopRadio()
  {
      radioRequested = false;
      radioTicket++;
      radioEnvelope = 0f;
      if (radio != null) { radio.Stop(); radio.clip = null; }
  }

  void StopMain(){legacyMainCueId=null;if(source==null)return;source.Stop();source.clip=null;remaining=0;}
  public void Stop(){legacyPendingCueId=null;StopRadio();FlushObservedHooks();StopPreview();StopNativeCue();StopVoice();worldTicket++;epoch++;serial++;world=null;musicPending=false;originalSting=null;StopAllCoroutines();loadingSamples.Clear();music?.Stop();ambience?.Stop();effects?.Stop();uiEffects?.Stop();foreach(var a in fading){a.Stop();Destroy(a);}fading.Clear();StopMain();if(chime!=null){chime.Stop();chime.clip=null;}}
  public void SetPaused(bool value){if(paused==value)return;paused=value;foreach(var channel in new[]{music,ambience,effects,voice,native,radio}){if(channel==null)continue;if(value)channel.Pause();else channel.UnPause();}foreach(var a in fading){if(value)a.Pause();else a.UnPause();}if(source!=null){if(value)source.Pause();else source.UnPause();}if(chime!=null){if(value)chime.Pause();else chime.UnPause();}}
  void Update(){if(music==null)return;UpdateRadio();if(native!=null)native.volume=(nativeMusic?MusicVolume:nativeAmbience?AmbienceVolume:EffectsVolume)*nativeGain;music.volume=MusicVolume*musicGain;ambience.volume=AmbienceVolume*ambienceGain;effects.volume=EffectsVolume;uiEffects.volume=EffectsVolume;voice.volume=VoiceVolume*voiceGain;if(paused)return;for(int i=fading.Count-1;i>=0;i--){var a=fading[i];a.volume=Mathf.Max(0,a.volume-Time.unscaledDeltaTime/FadeSeconds);if(a.volume<=0||!a.isPlaying){a.Stop();Destroy(a);fading.RemoveAt(i);}}Taper(source,remaining==0);Taper(chime,true);if(!paused&&source!=null&&source.clip!=null&&!source.isPlaying&&remaining>0){remaining--;source.volume=EffectsVolume*sourceGain;source.Play();}}
  void Taper(AudioSource a,bool final){if(a==null||a.clip==null||!a.isPlaying)return;a.volume=EffectsVolume*(a==source?sourceGain:chimeGain)*(a.loop||!final?1:Mathf.Clamp01((a.clip.length-a.time)/FadeSeconds));}
  void OnDestroy()
  {
      Stop();
      if (proceduralRadio != null) Destroy(proceduralRadio);
      if (radio != null) Destroy(radio);
      foreach (var clip in clips.Values) Destroy(clip);
      clips.Clear();
      foreach (var clip in samples.Values) Destroy(clip);
      samples.Clear();
      if (launcherOnly && uiEffects != null) Destroy(uiEffects);
  }
 }
}
