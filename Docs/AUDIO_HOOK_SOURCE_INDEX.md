# Audio hook source index — 0.3.25

Generated from the source shipped in this archive. Each row is a syntactic dispatch expression, not a verified gameplay occurrence. Quoted literals are actual keys; concatenation and conditional expressions show how title-local keys are constructed. `FindSample`, `World` and `NativeCue` rows also show backend routing. Dynamic forwarding is explained in AUDIO_HOOK_CATALOG.md.

258 dispatch expressions containing string literals. Paths are relative to Assets/Scripts.


## Core/CriticalHitTiming.cs

- L38: `sound?.Invoke("combat.aim.cancel")`
- L51: `sound?.Invoke("combat.aim.start")`
- L63: `sound?.Invoke("combat.timing.ready")`
- L67: `sound?.Invoke(critical ? "combat.timing.critical" : progress > End ? "combat.timing.late" : "combat.timing.early")`

## Core/RoomRuntime.cs

- L32: `Sound("item.pickup."+id,"item.pickup")`
- L36: `Sound("ui.firstaid")`
- L37: `Sound("item.consume." + id, "item.consume")`
- L38: `Sound("environment.animation." + RoomId + "." + o.Definition.Script + ".start", "environment.animation.start")`
- L48: `Sound("navigation." + previous + "." + id, "navigation.move")`
- L51: `Sound("nav.exit.room." + previous, "nav.exit.room")`
- L52: `Sound("nav.enter.room." + id, "nav.enter.room")`
- L76: `Sound("monster.death."+o.Definition.Script,"combat.monster.death","monster.death")`
- L77: `Sound("combat.gunshot")`
- L146: `Sound(target != null ? "item.use." + id + "." + target.Definition.Script : "item.use." + id, "item.use." + id, "item.use")`
- L172: `Sound("item.failed." + id, "item.use.fail", "item.failed")`
- L177: `Sound("item.success." + id, "item.use.success", "item.success")`
- L182: `Sound("item.success." + id, "item.use.success", "item.success")`
- L189: `Sound("puzzle.gate.switch." + (o.Definition.Index-9), "puzzle.gate.switch")`
- L213: `Sound("interaction." + RoomId + "." + o.Definition.Script + "." + interactionType, interactionType == "E" ? "interaction.eye" : interactionType == "H" ? "interaction.hand" : "interaction.mouth")`
- L216: `Sound("puzzle." + RoomId + "." + o.Definition.Script + ".action", "puzzle." + RoomId + ".action")`

## Runtime/Orphan1/Orphan1CombatRuntime.cs

- L56: `Sound("combat.aim.cancel")`
- L104: `Sound("combat.reload.start")`
- L121: `Sound("combat.reload.complete", "combat.reload.end")`
- L134: `Sound(Equipped ? "combat.equip" : "combat.holster")`
- L175: `Sound("combat.player.hurt", "player.hurt")`
- L305: `Sound("monster.attack." + monster.Definition.Script, "combat.monster.attack", "monster.attack")`
- L306: `Sound("combat.player.hurt", "player.hurt")`
- L322: `Sound("combat.reload.start")`
- L347: `Sound("combat.reload.start")`
- L365: `Sound("monster.hurt." + monster.Definition.Script, "combat.monster.hurt", "monster.hurt")`

## Runtime/Orphan2/Orphan2CombatRuntime.cs

- L85: `Sound("combat.aim.cancel")`
- L161: `Sound("combat.player.hurt", "player.hurt")`
- L390: `Sound(Equipped ? "combat.equip" : "combat.holster")`
- L456: `Sound("combat.reload.start")`
- L497: `Sound("combat.reload.complete", "combat.reload.end")`
- L544: `Sound("monster.attack." + item.Definition.Script, "combat.monster.attack", "monster.attack")`
- L580: `Sound("monster.hurt." + item.Definition.Script, "combat.monster.hurt", "monster.hurt")`
- L582: `Sound("monster.death." + item.Definition.Script, "combat.monster.death", "monster.death")`
- L617: `Sound(weapon == Orphan2Weapon.SteelPipe ? "combat.pipe.swing" : "combat.gunshot")`

## Runtime/Orphan3/Orphan3CombatController.cs

- L118: `Sound("combat.enter." + EventId, "combat.enter")`
- L135: `Sound("monster.windup." + EventId, "monster.windup")`
- L136: `Sound("monster.recover." + EventId, "monster.recover")`
- L159: `Sound("combat.weapon.change." + item, "combat.equip")`
- L208: `Sound("combat.reload.start")`
- L233: `Sound("combat.player.heal", "ui.firstaid")`
- L243: `Sound("combat.fire.blocked")`
- L248: `Sound("combat.dryfire")`
- L257: `Sound("combat.miss")`
- L272: `Sound("combat.aim.start")`
- L280: `Sound(aligned ? "combat.timing.critical" : aimClock > aimDuration * .75f ? "combat.timing.late" : "combat.timing.early")`
- L293: `Sound("monster.hurt." + EventId, aligned ? "combat.hit.critical" : "combat.hit.weakpoint", "combat.monster.hurt", "monster.hurt")`
- L294: `Sound("combat.miss")`
- L323: `Sound("monster.death." + EventId, "combat.monster.death", "monster.death")`
- L346: `Sound("combat.victory")`
- L368: `Sound("combat.reload.complete", "combat.reload.end")`
- L376: `Sound("combat.timing.ready")`
- L450: `Sound("monster.attack.strong." + EventId, "monster.attack.strong", "monster.attack." + EventId, "combat.monster.attack", "monster.attack")`
- L451: `Sound("monster.attack." + EventId, "combat.monster.attack", "monster.attack")`
- L461: `Sound("combat.player.hurt", "player.hurt")`
- L462: `Sound("player.health.low")`
- L467: `Sound("combat.reload.cancel")`
- L468: `Sound("combat.aim.cancel")`
- L473: `Sound("combat.player.death")`

## Runtime/Orphan3/Orphan3Exploration.Phase3.cs

- L61: `Sound("puzzle." + (mode == 4 ? "strongbox" : "pearl") + ".fail", "puzzle.fail")`
- L66: `Sound("puzzle.strongbox.damage", "combat.player.hurt")`
- L91: `Sound("puzzle." + PuzzleAudioName(mode) + ".success", "puzzle.success")`
- L114: `Sound("elevator.floor.select." + floor, "elevator.floor.select")`
- L121: `Sound("elevator.travel")`
- L129: `Sound("story.chapter.exit." + S.Scenario, "story.chapter.exit")`
- L168: `Sound("story.chapter.enter." + chapter, "story.chapter.enter")`
- L178: `Sound(automatic ? "save.checkpoint" : "save.manual")`
- L185: `Sound("save.fail")`
- L205: `Sound("save.load")`
- L210: `Sound("load.fail")`

## Runtime/Orphan3/Orphan3Exploration.cs

- L140: `Sound("nav.blocked")`
- L150: `Sound("door.close.event." + S.Event, "door.close")`
- L153: `Sound("nav.exit.room." + S.Event, "nav.exit.room", "navigation.move")`
- L165: `Sound("nav.step." + S.Area + "." + S.Facing, "nav.step.forward", "nav.auto", "navigation.move")`
- L167: `Sound("nav.blocked")`
- L173: `Sound(direction == 1 ? "nav.turn.right" : direction == 2 ? "nav.turn.around" : "nav.turn.left", "nav.turn")`
- L247: `Sound("interaction." + AudioLocation + "." + id + ".E", "interaction.eye")`
- L295: `Sound("combat.reload.empty")`
- L298: `Sound("combat.reload.start")`
- L300: `Sound("combat.reload.complete", "combat.reload.end")`
- L319: `Sound("combat.weapon.change." + item, "combat.equip")`
- L326: `Sound("item.heal." + item, "ui.firstaid")`
- L327: `Sound("combat.player.heal")`
- L360: `Sound("interaction." + AudioLocation + "." + id + ".H", "interaction.hand")`
- L363: `Sound("item.use." + item + "." + id, "item.use." + item, "item.use")`
- L368: `Sound("item.failed." + item, "item.use.fail", "item.failed")`
- L369: `Sound("item.success." + item, "item.use.success", "item.success")`
- L375: `Sound(executedRules != before ? "item.success." + item : "item.failed." + item, executedRules != before ? "item.use.success" : "item.use.fail")`
- L380: `Sound("item.consume." + item, "item.consume")`
- L397: `Sound("elevator.menu.open")`
- L401: `Sound("door.try." + id, "door.try")`
- L413: `Sound("door.locked." + id, "door.locked")`
- L419: `Sound("door.blocked." + id, "door.blocked")`
- L425: `Sound("door.open." + id, "door.open", "nav.enter.room." + destination, "navigation.move")`
- L472: `Sound("item.pickup." + id, "item.pickup")`
- L490: `Sound(transition.StartsWith("ELEVATOR", StringComparison.Ordinal) ? "elevator.arrive." + layout : layout > previousFloor ? "nav.stairs.up" : "nav.stairs.down", "navigation.move")`
- L677: `Sound("object.change." + AudioLocation + "." + i + ".A." + e[2], "object.change")`
- L683: `Sound("object.change." + AudioLocation + "." + i + ".B." + e[2], "object.change")`
- L700: `Sound("item.pickup." + i, "item.pickup")`
- L707: `Sound("item.consume." + i, "item.consume")`
- L719: `Sound("item.ammo.pickup." + i, "item.ammo.pickup", "item.pickup")`
- L741: `Sound(S.World == 1 ? "world.enter.normal" : "world.enter.otherworld", "world.transition")`
- L787: `Sound("puzzle.phone.success", "puzzle.success")`

## Runtime/Orphan3/Orphan3PuzzleState.cs

- L66: `Sound("puzzle.paper.pickup")`
- L78: `Sound("puzzle.paper.rotate")`
- L261: `Sound(minutes > 0 ? "puzzle.clock.step.forward" : "puzzle.clock.step.back", "puzzle.clock.tick")`
- L270: `Sound("puzzle.strongbox.key." + digit, "puzzle.strongbox.key")`
- L278: `Sound("puzzle.sand.pour." + Capacities[from] + "." + Capacities[to], "puzzle.sand.pour")`
- L284: `Sound("puzzle.pearl.place." + item + "." + slot, "puzzle.pearl.place")`

## Unity/GameAudio.cs

- L231: `Hook("sound." + index)`
- L255: `FindSample(new[]{"music."+key},(c,gain)=>{})`
- L345: `FindSample(keys.ToArray(), (clip, gain) => { if (e != epoch || ticket != nativeTicket || native == null) return; if (clip == null) { try { clip = Resolve(id); } catch (Exception ex) { log?.Invoke("AUDIO native MIDI failed " + id + ": " + ex.Message); return; } } nativeMusic = musicChannel; nativeAmbience = id == "01000237"; nativeGain = gain; native.volume = (nativeMusic ? MusicVolume : nativeAmbience ? AmbienceVolume : EffectsVolume) * nativeGain; native.clip = clip; native.loop = loop; native.Play(); if (paused) native.Pause(); log?.Invoke("AUDIO native cue " + id + " loop=" + loop); })`
- L471: `Hook("combat.radio.stop")`
- L474: `Hook("combat.radio.start")`
- L479: `FindSample(new[] { "combat.radio.static" }, (clip, gain) => { if (ticket != radioTicket || !radioRequested) return; if (clip == null) { if (proceduralRadio == null) proceduralRadio = MakeRadioStatic(); clip = proceduralRadio; gain = 1f; } radioGain = gain; radio.clip = clip; radio.volume = 0f; radio.Play(); if (paused) radio.Pause(); })`

## Unity/Orphan3/Orphan3RoomPreview.Audio.cs

- L56: `NativeCue("01000233", false, false, "ui.sound.enabled")`
- L57: `NativeCue("01000235", false, false, "combat.gunshot")`
- L58: `NativeCue("01000236", false, false, "combat.shotgun")`
- L59: `NativeCue("01000237", true, false, "ambience.event.10")`
- L60: `NativeCue("01000238", false, false, "combat.stick.swing", "combat.pipe.swing")`
- L61: `NativeCue("01000239", false, false, "cutscene.cue.5")`
- L62: `NativeCue("0100023a", false, false, "monster.move." + Combat.EventId, "monster.move")`
- L63: `NativeCue("0100023c", true, true, "combat.buildup")`
- L64: `NativeCue("0100023b", false, true, "music.boss")`
- L65: `NativeCue("01000234", false, false, "nav.exit.sting")`
- L83: `AudioUi("ui.select")`
- L86: `AudioUi("ui.hover")`
- L97: `World(title ? "menu" : WorldPresentationState.FromOrphan3(s.World), title ? "0100023b" : null)`
- L105: `AudioUi("ui.menu.open")`
- L108: `AudioUi("ui.menu.open")`
- L109: `AudioUi(inventoryOpen ? "ui.inventory.open" : "ui.inventory.close")`
- L110: `AudioUi(mapOpen ? "ui.map.open" : "ui.map.close", "ui.map")`
- L111: `AudioUi("ui.map.floor." + mapFloor, "ui.map")`
- L113: `AudioUi(inventoryIndex / 16 != wasIndex / 16 ? "ui.inventory.page" : "ui.inventory.select")`
- L114: `AudioUi(selectorOpen ? "ui.interaction.open" : "ui.interaction.close")`
- L115: `AudioUi(pauseOpen ? "ui.pause.open" : "ui.pause.close")`
- L116: `AudioUi(selectorOptionsOpen ? "ui.options.open" : "ui.options.close")`
- L119: `AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(wasPuzzle) + ".close", "puzzle.close")`
- L120: `AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(s.PendingMode) + ".open", "puzzle.open")`
- L122: `AudioUi("combat.exit")`
- L128: `AudioUi("cutscene.start." + sequenceId, "cutscene.start")`
- L130: `AudioUi("cutscene.line." + sequenceId + "." + narrative, "cutscene.line")`
- L131: `AudioUi("dialogue.open")`
- L138: `AudioUi("dialogue.scroll")`
- L142: `AudioUi("dialogue.close")`
- L161: `AudioUi("ui.slider.change." + key, "ui.slider.change")`

## Unity/Orphan3/Orphan3RoomPreview.Puzzles.cs

- L48: `AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(mode) + ".submit")`
- L52: `AudioUi("puzzle.sand.wrong", "puzzle.fail")`
- L67: `AudioUi("puzzle." + Orphan3Exploration.PuzzleAudioName(mode) + ".fail", "puzzle.fail")`
- L110: `AudioUi("puzzle.paper.drop")`
- L182: `AudioUi("puzzle.sand.deselect")`
- L184: `AudioUi("puzzle.sand.select")`
- L188: `AudioUi("puzzle.sand.switch")`
- L213: `AudioUi("puzzle.pearl.select." + id, "puzzle.pearl.select")`
- L230: `AudioUi("elevator.menu.cancel")`

## Unity/Orphan3/Orphan3RoomPreview.SelectorOptions.cs

- L221: `AudioUi(enhanced ? "ui.preset.enhanced" : "ui.preset.classic")`

## Unity/Orphan3/Orphan3RoomPreview.cs

- L74: `AudioUi("ui.menu.new")`
- L99: `AudioUi("ui.menu.continue")`
- L141: `AudioUi("cutscene.end." + sequenceId, "cutscene.end")`
- L164: `AudioUi("dialogue.advance")`
- L180: `AudioUi("ui.inventory.return")`
- L208: `AudioUi("ui.interaction.select." + (action == 1 ? "E" : action == 2 ? "H" : "I"), "ui.select")`
- L224: `AudioUi("ui.inventory.examine")`
- L255: `AudioUi("item.target.select")`
- L264: `AudioUi("puzzle.phone.key." + (digit == 10 ? "star" : digit == 11 ? "hash" : digit.ToString()), "puzzle.phone.key")`
- L268: `AudioUi("puzzle.phone.correct")`
- L307: `AudioUi("dialogue.skip")`
- L322: `AudioUi("puzzle.phone.incorrect", "puzzle.fail")`
- L859: `AudioUi("dialogue.skip")`

## Unity/RoomPreview.AudioHooks.cs

- L40: `UIHook("world.enter." + world, "world.transition")`
- L43: `UIHook(dissolve ? "transition.begin" : "transition.end")`
- L44: `UIHook(pauseOpen ? "ui.pause.open" : "ui.pause.close")`
- L45: `UIHook(map ? "ui.map.open" : "ui.map.close")`
- L46: `UIHook("ui.map.floor." + runtime.RoomId)`
- L49: `UIHook("ui.inventory.page")`
- L50: `UIHook("ui.inventory.select")`
- L52: `UIHook(selector ? "ui.interaction.open" : "ui.interaction.close")`
- L55: `UIHook("puzzle." + audioWasPuzzle + ".close", "puzzle.close")`
- L56: `UIHook("puzzle." + puzzle + ".open", "puzzle.open")`
- L58: `UIHook("combat.player.death")`
- L59: `UIHook(runtime.Combat.Active ? "combat.enter" : "combat.exit")`
- L62: `UIHook(languageOpen ? "ui.language.open" : "ui.language.close")`
- L63: `UIHook(optionsOpen ? "ui.options.open" : "ui.options.close")`
- L64: `UIHook("ui.menu.open")`
- L68: `UIHook(audioPresentationKind + ".close")`
- L76: `UIHook(IsDocumentPage(request) ? "doc.scroll" : "dialogue.scroll")`

## Unity/RoomPreview.Controls.cs

- L28: `UIHook("ui.controls.open")`
- L36: `UIHook("ui.controls.close")`
- L45: `UIHook("ui.keybind.start")`
- L67: `UIHook("ui.back", "ui.select")`
- L89: `UIHook("ui.keybind.reject")`
- L94: `UIHook("ui.keybind.accept", "ui.select")`
- L142: `UIHook("ui.keybind.reset")`

## Unity/RoomPreview.Keyboard.cs

- L120: `UIHook("ui.back")`
- L130: `UIHook("ui.back")`
- L162: `UIHook("dialogue.skip", "ui.select")`
- L166: `UIHook("dialogue.advance", "ui.select")`
- L187: `UIHook("ui.back")`
- L199: `UIHook("ui.back")`
- L203: `UIHook("ui.back")`
- L241: `UIHook("ui.select")`
- L268: `UIHook("ui.map", "ui.select")`
- L278: `UIHook("ui.select")`
- L288: `UIHook("ui.select")`
- L349: `UIHook("ui.interaction.select." + (slot == 9 ? "E" : slot == 17 ? "M" : "H"), "ui.select")`
- L357: `UIHook("ui.select")`
- L368: `UIHook("ui.inventory.close", "ui.back")`
- L375: `UIHook("ui.inventory.examine")`
- L388: `UIHook("ui.select")`
- L398: `UIHook("ui.back")`
- L417: `UIHook("ui.map", "ui.select")`

## Unity/RoomPreview.Options.cs

- L38: `UIHook(enhanced ? "ui.preset.enhanced" : "ui.preset.classic")`

## Unity/RoomPreview.SequelDocuments.cs

- L48: `Hook("navigation.lightWaitingRoomDrawing." + previous, "navigation.move")`

## Unity/RoomPreview.cs

- L290: `World(startMenu ? "menu" : WorldKey())`
- L361: `UIHook("story.ending")`
- L361: `UIHook("ui.inventory.return")`
- L362: `Hook("save.checkpoint")`
- L362: `Hook("save.fail")`
- L440: `UIHook("ui.menu.continue", "save.load", "ui.select")`
- L447: `UIHook("load.fail")`
- L781: `UIHook("ui.map", "ui.select")`
- L808: `UIHook(audioPresentationKind + ".close")`
- L810: `UIHook(audioPresentationKind + ".open")`
- L831: `World(startMenu ? "menu" : WorldKey())`
- L858: `UIHook("ui.hover")`
- L886: `UIHook(hook, "ui.select")`
- L904: `UIHook("ui.inventory.open", "ui.select")`
- L1077: `Sound(hook + "." + runtime.RoomId + "." + action.Definition.Script, specific, hook)`
- L1302: `UIHook("ui.map", "ui.select")`
- L1334: `UIHook("ui.inventory.close", "ui.back")`

## Unity/ScriptBootstrap.Audio.cs

- L64: `LauncherHook("ui.selector.hover", "ui.hover")`

## Unity/ScriptBootstrap.GeneralOptions.cs

- L20: `LauncherHook("ui.options.open")`
- L29: `LauncherHook("ui.options.close")`
- L58: `LauncherHook("ui.interface.change", "ui.select")`
- L59: `LauncherHook("ui.setting.change", "ui.select")`
- L60: `LauncherHook("ui.select")`
- L192: `LauncherHook("ui.preset.classic")`
- L193: `LauncherHook("ui.preset.enhanced")`

## Unity/ScriptBootstrap.Importer.cs

- L65: `LauncherHook("ui.selector.unavailable")`
- L69: `LauncherHook("ui.selector.game.SH" + (index / 2 + 1), "ui.select")`
- L71: `LauncherHook("ui.import.open", "ui.select")`
- L72: `LauncherHook("ui.selector.refresh", "ui.select")`
- L73: `LauncherHook("ui.menu.back", "ui.back")`
- L193: `LauncherHook("ui.import.fail")`
- L221: `LauncherHook("ui.import.success")`
- L226: `LauncherHook("ui.import.fail")`

## Unity/ScriptBootstrap.Mods.cs

- L32: `LauncherHook("ui.mod.open")`
- L62: `LauncherHook("ui.mod.close")`
- L77: `LauncherHook("ui.mod.apply")`
- L113: `LauncherHook(modCatalog.Entries[index].Enabled ? "ui.mod.enable" : "ui.mod.disable", "ui.mod.toggle")`
- L120: `LauncherHook("ui.mod.reorder")`

## Unity/ScriptBootstrap.cs

- L39: `LauncherHook("ui.launch")`
- L40: `LauncherHook("ui.selector.open")`
- L111: `LauncherHook("ui.selector.open")`
