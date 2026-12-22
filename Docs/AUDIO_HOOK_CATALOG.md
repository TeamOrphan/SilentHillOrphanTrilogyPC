# Silent Hill: Orphan trilogy — audio hook catalog

**Experimental 0.3.25 | Modder reference | Source-based, not exhaustive runtime verification**

See [Audio hook source index](AUDIO_HOOK_SOURCE_INDEX.md) for literal-bearing dispatch expressions and source lines, including conditional keys and aliases. This reference and its pre-generated index are documentation only; no external tool is required to use audio replacements.

## Installing audio

Place replacements beside the external GameData directory, not in the Unity Assets directory. Examples:

```
Mods/MySoundPack/
  manifest.json
  shared/audio/audio_map.ini
  shared/audio/click.ogg
  sh/audio/audio_map.ini
  sh/audio/old_door.wav
  sh2/audio/audio_map.ini
  sh3/audio/audio_map.ini
Overrides/shared/audio/audio_map.ini
Overrides/sh3/audio/audio_map.ini
```

The title folders are `sh` (Orphan 1), `sh2` (Orphan 2), `sh3` (Orphan 3). The launcher reads the shared tier. Supported sampled formats: OGG, WAV, MP3. Raw original MIDI replacement paths remain title-specific (`sfx/mid` for SH1/2, `volumes/01` for SH3). Original JAR resources must be installed by the player. No original media or SoundFonts are included here.

An `audio_map.ini` contains exact, case-sensitive keys and relative paths. Multiple keys can point to one file, and comma-separated files are randomized alternatives. Alternatively name a file after the exact hook, e.g. `ui.select.ogg`. No wildcard syntax. Paths must stay relative to the mapping folder; do not use `..` or absolute paths.

```ini
# shared/audio/audio_map.ini
ui.select = click.ogg
ui.hover = hover.ogg
ui.soundfont.change = accepted.ogg
combat.gunshot = gun1.ogg, gun2.ogg, gun3.ogg
ui.inventory.open = bag_open.wav
ui.inventory.close = bag_close.wav
music.menu = menu.ogg
```

```ini
# sh3/audio/audio_map.ini
# Stair directions are dispatched on confirmed floor travel:
nav.stairs.up = stairs_up.wav
nav.stairs.down = stairs_down.wav
combat.shotgun = shotgun.ogg
puzzle.phone.key.star = phone_star.wav
voice.en.415 = lines/en_415.ogg
```

**Resolution:** enabled mod packages in load order, then loose Overrides, then original folders. All title-local override packages are considered before shared override packages. Within each package, keys are attempted in the supplied specific-to-generic order, with mapped candidates before exact-filename candidates. A title-local generic can therefore win over a shared specific key. Each dispatch selects at most one sample; separate events (e.g., an attempted door action and successful transition) can each play a sound. Missing/unmapped semantic hooks are silent; native cue paths use original MIDI where applicable. Classic/audio replacement Off disables sampled hooks for that title, not the user's selected SoundFont. Launcher hooks are shared and independent of game presets.

### Shared SoundFont

Launcher → General Options → Audio Options → Shared SoundFont. Paste the path to an existing `.sf2`, choose **Load SF2**; the file must parse with MeltySynth before the saved preference is updated. **Use default** restores `StreamingAssets/Audio/TimGM6mb.sf2`. Selection persists across the trilogy and applies when launching a game. A missing or invalid saved custom font falls back to the default, and an unavailable default disables MIDI synthesis without disabling sampled replacements. The selected SoundFont is not copied into the game, does not alter OGG/WAV/MP3, and is not affected by graphics/audio replacement presets.

## 0.3.16 audio-map volume extension

`hook = filename = volume` is optional; old two-field lines still use gain 1. Use a decimal point and a finite value from 0 to 1. Invalid values use 1; finite out-of-range values clamp. Blank filenames are unassigned and continue the existing fallback search, including direct hook-named samples. An assigned, decodable file at gain 0 is intentionally muted, not a fallback. One gain applies to a comma-separated random pool.

```ini
music.menu = menu.ogg = 0.8
combat.gunshot = gun1.wav, gun2.wav, gun3.wav = 0.85
ui.select = click.ogg
ui.hover =
```

The gain multiplies the existing playback channel volume and Unity master listener volume. It is stored per resolution candidate, not per cached clip. Advanced Audio Options edits one explicitly selected map at a time, supports previews, reset, search and filters, and applies saved changes to subsequent playback requests. Existing playing loops are not restarted. Direct named samples recognized by the registry can acquire explicit entries through the mixer. Previews use the replacement gain and current master listener rather than simulating all gameplay channel routing.

Starting in 0.3.18, launcher startup and game import create missing `Overrides/sh/audio/audio_map.ini`, `Overrides/sh2/audio/audio_map.ini` (or `Overrides/sh2/a/audio` for legacy extracted layout), `Overrides/sh3/audio/audio_map.ini`, and `Overrides/shared/audio/audio_map.ini` as applicable. Overrides is beside GameData. Templates list generic identifier-independent events only; no voice-line, room, object, script, resource-ID or other exact-ID combinations are generated. Existing files are left untouched. General Options → Audio Options → Refresh All Installed Audio Maps adds missing generic entries to these files, including Shared, without deleting any exact keys or rewriting assigned lines. Existing GameData audio maps are still read as legacy fallback maps. Advanced Audio defaults to the title's loose Overrides map; legacy maps and enabled mod maps remain selectable. Actual observed keys remain recorded in `GameData/log/<title folder>/audio_hooks_observed.txt` for reference and mixer discovery, but are not merged into generated templates. Consult this catalog and the source index for precise dispatch behavior.

## Key notation

Uppercase tokens below are placeholders, **not literal keys**. `ROOM`, `SCRIPT`, `ITEM` are original title-local IDs in SH1/2. SH3 uses numeric decimal IDs; `LOCATION` is `eventN` inside a room or `areaN` in corridors. `ENEMY` is a script ID (SH1/2) or event ID (SH3). `LANG` is a language code, `INDEX` is the actual localization index. Use exact case (`E`, `H`, `M`, `I`, `SH1`, etc.). Arrows indicate fallback alternatives within one request, not extra sounds.

## Launcher and options

| Hook | Event |
|---|---|
| `ui.launch`, `ui.selector.open` | Launcher enabled; selector shown on entry/return |
| `ui.selector.hover` → `ui.hover` | Enter a different enabled launcher button |
| `ui.selector.game.SH1`, `.SH2`, `.SH3` → `ui.select` | Choose installed game |
| `ui.selector.unavailable`, `ui.selector.refresh` | Rejected selection route / refresh status |
| `ui.import.open`, `ui.import.success`, `ui.import.fail` | Original JAR importer |
| `ui.mod.open`, `ui.mod.close`, `ui.mod.apply` | Mod manager lifecycle |
| `ui.mod.enable`, `ui.mod.disable` → `ui.mod.toggle`; `ui.mod.reorder` | Actual mod order/enable change |
| `ui.options.open`, `ui.options.close` | General options and game options |
| `ui.interface.change`, `ui.setting.change` → `ui.select` | Launcher option accepted |
| `ui.preset.classic`, `ui.preset.enhanced` | Apply preset |
| `ui.soundfont.change`, `ui.soundfont.fail`, `ui.soundfont.reset` | Validated SF2 selection, failure, or default restore |

## UI, dialogue and inventory

| Hook family | Coverage / trigger |
|---|---|
| `ui.select`, `ui.back`, `ui.hover` | SH1–3 UI; common feedback; hover is edge-triggered |
| `ui.menu.open`, `ui.menu.new`, `ui.menu.continue`, `ui.menu.back` | Title menu; exact paths differ by title |
| `ui.pause.open`, `ui.pause.close`, `ui.options.open`, `ui.options.close` | SH1–3 modal state changes |
| `ui.controls.open`, `ui.controls.close`, `ui.keybind.start`, `ui.keybind.accept`, `ui.keybind.reject`, `ui.keybind.reset` | SH1/2 rebinding |
| `ui.language.open`, `ui.language.close`, `ui.language.change` | Legacy menu lifecycle, change in titles with language selection |
| `ui.slider.change.KEY` → `ui.slider.change` | SH3 audio slider edits, throttled |
| `ui.inventory.open`, `.close`, `.page`, `.select`, `.examine`, `.return` | SH1–3, inventory lifecycle; return from examine only when bag actually restored |
| `ui.interaction.open`, `.close`, `.select.E`, `.select.H`, `.select.M`, `.select.I` | Selector changes and accepted action paths (M SH1; SH3 E/H/I) |
| `ui.map.open`, `ui.map.close`, `ui.map.floor.FLOOR`, `ui.map` | Map lifecycle and floor selection; SH1/2 map IDs differ from SH3 numeric floor |
| `dialogue.open`, `.advance`, `.skip`, `.close`, `.scroll`, `.choice.select` | Title-specific dialogue routes; SH1/2 choice callback |
| `doc.open`, `doc.close`, `doc.scroll` | SH1/2 document presentation |
| `cutscene.open`, `cutscene.close` | SH1/2 presentation (opcode 55) |
| `cutscene.start.SEQUENCE`, `cutscene.line.SEQUENCE.LINE`, `cutscene.end.SEQUENCE` → corresponding generic | SH3 sequence ID and zero-based line within sequence |
| `voice.LANG.INDEX` → `voice.INDEX` | All titles, source localization index, voice channel |
| `doc.voice.LANG.INDEX` → `doc.voice.INDEX` → `voice.LANG.INDEX` → `voice.INDEX` | SH1/2 document voice |
| `sound.INDEX` | Independent localized-line SFX |

## Objects and items

| Hook | Event |
|---|---|
| `interaction.ROOM.SCRIPT.E/H/M` → `interaction.eye/hand/mouth` | SH1/2 accepted look/hand/mouth callbacks |
| `interaction.LOCATION.OBJECT.E/H` → `interaction.eye/hand` | SH3 look/hand; object ID may be reused in different locations |
| `item.pickup.ITEM` → `item.pickup` | Inventory add/grant |
| `item.consume.ITEM` → `item.consume` | Removal/consumption |
| `item.use.ITEM.TARGET` → `item.use.ITEM` → `item.use` | Accepted use; target is script ID in SH1/2 or numeric object in SH3 |
| `item.success.ITEM` → `item.use.success` → `item.success` | Confirmed legacy VM result; SH3 rule execution (some paths omit final generic alias) |
| `item.failed.ITEM` → `item.use.fail` → `item.failed` | Legacy rejection and SH3 rule rejection (some paths omit final alias) |
| `item.target.select` | SH3 standalone item selected for targeting |
| `ui.firstaid`, `item.heal.ITEM`, `combat.player.heal` | Healing paths; SH1/2 first-aid consumption, SH3 heal |
| `item.ammo.pickup.POOL` → `item.ammo.pickup` → `item.pickup` | SH3 counter-backed ammunition grant |
| `object.change.LOCATION.OBJECT.A.VALUE` / `.B.VALUE` → `object.change` | SH3 native state array change; A and B distinguish the original fields |
| `environment.animation.ROOM.SCRIPT.start` → `environment.animation.start` | SH1/2 opcode 50 animation request, not every animation frame |

## Navigation and doors

| Hook | Coverage |
|---|---|
| `navigation.FROM.TO` → `navigation.move` | SH1/2 committed VM transition |
| `nav.exit.room.ROOM`, `nav.enter.room.ROOM` → generic | SH1/2 transition excluding recognized map rooms; SH3 event enter/exit |
| `nav.auto.ROOM.SCRIPT`, `nav.turn.ROOM.SCRIPT` → direction alias → generic | SH1/2 accepted direct navigation callback |
| `nav.step.AREA.FACING` → `nav.step.forward` → `nav.auto` → `navigation.move` | SH3 accepted corridor step |
| `nav.step.forward`, `nav.step.back`, `nav.turn.left`, `.right`, `.around` | Direction aliases where original navigation exposes them |
| `nav.stairs.up`, `nav.stairs.down` | SH2 stair cursor callbacks and SH3 committed floor change |
| `nav.blocked` | SH3 failed corridor move |
| `door.try.ID`, `door.locked.ID`, `door.blocked.ID`, `door.open.ID` → generic | SH3 ordinary door selector; locked/blocked/open are distinct outcomes |
| `door.close.event.EVENT` → `door.close` | SH3 departure from room (no separate closing animation) |
| `elevator.menu.open`, `elevator.menu.cancel`, `elevator.floor.select.FLOOR` → generic | SH3 floor selector; cancel on explicit Back button |
| `elevator.travel`, `elevator.arrive.FLOOR` | SH3 different-floor travel, immediate rather than timed animation |
| `world.enter.normal`, `world.enter.otherworld` → `world.transition` | SH1–3 world change |
| `transition.begin`, `transition.end` | SH1/2 preparation/dissolve lifecycle |
| `nav.exit.sting` | SH3 native cue action 9 |

SH3 verified direct connector selectors (Kind 0): 98 → floor 2, area 45, facing 2; 154 → floor 1, area 27, facing 0; 161 → floor 3, area 53, facing 0; 203 → floor 2, area 47, facing 0. Kind 1 object 98 is **not** a staircase. Elevator selectors: 210, 217, 224. Elevator arrival areas: floor 1=36, floor 2=49, floor 3=55. Source `Orphan3Exploration.cs` and `.Phase3.cs`.

SH1/2 door materials and open/locked outcomes are not inferred from arbitrary VM transitions. Use the title-local `interaction` and `navigation` keys to author exact sounds; a fully verified individual door manifest requires the original room/script corpus and gameplay outcome audit. Do not map fictitious material keys expecting them to fire.

## Combat

| Hook | Coverage / event |
|---|---|
| `combat.enter.ENEMY` → `combat.enter`, `combat.exit` | SH3 encounter lifecycle; SH1/2 generic enter/exit |
| `combat.equip`, `combat.holster`, `combat.weapon.change.ITEM` | SH1/2 toggle; SH3 selected weapon |
| `combat.gunshot`, `combat.shotgun`, `combat.pipe.swing`, `combat.stick.swing` | Native/semantic discharge; shotgun SH3, stick SH3, pipe SH2 |
| `combat.dryfire`, `combat.fire.blocked` | SH3 empty gun or fire during reload |
| `combat.reload.start`, `combat.reload.complete` → `combat.reload.end` | SH1–3 reload |
| `combat.reload.empty`, `combat.reload.cancel` | SH3 standalone reload unable to add rounds / death interrupts reload |
| `combat.aim.start`, `combat.aim.cancel`, `combat.timing.ready`, `combat.timing.critical`, `combat.timing.early`, `combat.timing.late` | SH3 retained-point timing lifecycle |
| `combat.miss`, `combat.hit.critical`, `combat.hit.weakpoint` | SH3 timing result, damage hooks are aliases of monster hurt |
| `monster.move.ENEMY` → `monster.move` | SH3 native movement cue |
| `monster.windup.ENEMY`, `monster.recover.ENEMY` → generic | SH3 phase entry |
| `monster.attack.strong.ENEMY` → `monster.attack.strong` → `monster.attack.ENEMY` → `combat.monster.attack` → `monster.attack` | SH3 strong attack; standard attack family SH1–3 |
| `monster.hurt.ENEMY` → `combat.monster.hurt` → `monster.hurt` | SH1–3 damage paths; SH3 timing-hit alias inserted before generic hurt |
| `monster.death.ENEMY` → `combat.monster.death` → `monster.death` | SH1–3 defeat |
| `combat.player.hurt` → `player.hurt`, `combat.player.death` | SH1–3 player damage/death |
| `player.health.low` | SH3 health crosses 25 downwards and remains alive; one-shot, not heartbeat loop |
| `combat.victory` | SH3 committed non-debug victory |

## Puzzles

SH1/2: `puzzle.ROOM.SCRIPT.action` → `puzzle.ROOM.action` for slot 32; `puzzle.ROOM.open/close` → `puzzle.open/close` for recognized modals. `puzzle.gate.switch.0` through `.3` → `puzzle.gate.switch` for accepted SH1 gate action. Clock-native protected MIDI remains separate. Slot 32 also handles some direct navigation; don't assume every slot-32 call is a puzzle solution.

SH3 mode names: `phone`, `paper`, `clock`, `strongbox`, `sand`, `pearl`, `elevator`. Lifecycle `puzzle.NAME.open`, `.close` → generic, `.submit`, `.success`, `.fail` where dispatched; not every mode implements every action.

| Puzzle | Additional actual keys |
|---|---|
| Phone | `puzzle.phone.key.0`–`.9`, `.star`, `.hash` → `puzzle.phone.key`; `puzzle.phone.correct`, `puzzle.phone.success` |
| Paper | `puzzle.paper.pickup`, `.rotate`, `.drop` |
| Clock | `puzzle.clock.step.forward`, `.step.back` → `puzzle.clock.tick` |
| Strongbox | `puzzle.strongbox.key.DIGIT` → `puzzle.strongbox.key`, `.damage` → `combat.player.hurt`, `.fail` |
| Sand | `puzzle.sand.select`, `.deselect`, `.pour.FROMCAPACITY.TOCAPACITY` → `.pour`, `.switch`, `.wrong` → `puzzle.fail` |
| Pearl | `puzzle.pearl.select.ITEM` → `.select`, `.place.ITEM.SLOT` → `.place`, `.fail` |
| Elevator | See navigation section |

## Music, ambience, native cues and story

`music.menu`, `music.normal`, `music.otherworld` and `ambience.menu`, `ambience.normal`, `ambience.otherworld` are optional loops. They do not alter progression. `music.sting.lr`, `music.sting.sh_bgmusic` → original cue names are SH1/2 native sting replacements. Any raw SH1/2 cue ID invoked by opcode 23/57 can be mapped to a sample or overridden as MIDI; do not invent IDs. SH3 `music.menu` uses `0100023b` as original fallback. The original SH3 cue actions have the following semantic alternatives (then raw cue ID, then original MIDI):

| Action | Key(s) | Raw ID |
|---:|---|---|
| 0 | `ui.sound.enabled` | `01000233` |
| 1 | `combat.gunshot` | `01000235` |
| 2 | `combat.shotgun` | `01000236` |
| 3 | `ambience.event.10` | `01000237` |
| 4 | `combat.stick.swing` → `combat.pipe.swing` | `01000238` |
| 5 | `cutscene.cue.5` | `01000239` |
| 6 | `monster.move.ENEMY` → `monster.move` | `0100023a` |
| 7 | `combat.buildup` | `0100023c` |
| 8 | `music.boss` | `0100023b` |
| 9 | `nav.exit.sting` | `01000234` |

SH3 `story.chapter.exit.CHAPTER` and `story.chapter.enter.CHAPTER` → generic; legacy `story.ending` at end-room return to title. `save.checkpoint` and `save.fail` SH1–3; `save.manual` SH3; `save.load` and `load.fail` on checkpoint restore paths. Save events are not generic UI clicks.

## Finding exact IDs and debugging

The game logs `AUDIO request key -> fallback`, sample file paths, cached selections and misses in existing per-title audio logs (`GameData/log`), plus `GameData/log/launcher_audio.txt`. Check a real event in-game and copy its exact requested key; avoid guessing IDs or putting placeholder names into a map. A native cue may be suppressed by original sting/world rules. Source index shows code expressions and locations for more detail.

## Remaining work / unsupported names

The historical inventory was an aspirational backlog, not an implemented API. This pass covers the readily identifiable code events, but does **not** implement every proposed family. Outstanding: complete title-specific door/material and terrain manifests; individual SH1/2 puzzle outcomes beyond the known callbacks; per-frame animation and prop classifications; room-specific/character-specific music/ambience override loops; heartbeat loop; credits/flashback semantic sequence classifications; fully symmetric mouse/keyboard hooks for all selectors, notification and cancel routes; precise SH1/2 combat aim/miss/interrupt/heal parity; separate paper move/join, phone clear/fail/hangup, pearl return, and several other proposed special-case hooks. These require additional source/data tracing and runtime validation, and are not advertised as working keys. Use the existing generic and exact-ID hooks meanwhile. See the generated source index for the authoritative code expressions, not the backlog. No Unity compilation or game playback testing was possible in the authoring environment.

### 0.3.15 additions

Enhanced SH1/SH2 timing reuses `combat.aim.start`, `combat.aim.cancel`, `combat.timing.ready`, `combat.timing.critical`, `combat.timing.early` and `combat.timing.late`. These are timing-result notifications, not guaranteed damage events; original hit/monster-hurt dispatch remains authoritative. SH2 file examination uses the existing `doc.open`, `doc.close`, and `doc.scroll` viewer routes. The source index includes the new timing callback dispatches. No audio mapping format changes.

## 0.3.22 combat atmosphere

`combat.radio.static` is a loop on the ambience channel, with original procedural noise fallback. `combat.radio.start` and `combat.radio.stop` are optional one-shots on the effects channel. Static is enabled by Enhanced Audio and its own toggle, independent of Enhanced Combat. Replacement Audio is required for external samples; a mapped gain of zero mutes the mapped loop. The loop gain is multiplied by ambience volume, radio volume, and master volume.
