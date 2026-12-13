using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace SilentHillPort.Core
{
    public static class AudioHookRegistry
    {
        // Union of static dispatch keys across the trilogy; runtime registry also learns exact requested keys.
        public static readonly string[] StaticHooks =
        {
            "ambience.event.10",
            "combat.aim.cancel",
            "combat.aim.start",
            "combat.buildup",
            "combat.radio.static",
            "combat.radio.start",
            "combat.radio.stop",
            "combat.dryfire",
            "combat.enter",
            "combat.equip",
            "combat.exit",
            "combat.fire.blocked",
            "combat.gunshot",
            "combat.hit.critical",
            "combat.hit.weakpoint",
            "combat.holster",
            "combat.miss",
            "combat.monster.attack",
            "combat.monster.death",
            "combat.monster.hurt",
            "combat.pipe.swing",
            "combat.player.death",
            "combat.player.heal",
            "combat.player.hurt",
            "combat.reload.cancel",
            "combat.reload.complete",
            "combat.reload.empty",
            "combat.reload.end",
            "combat.reload.start",
            "combat.shotgun",
            "combat.stick.swing",
            "combat.timing.critical",
            "combat.timing.early",
            "combat.timing.late",
            "combat.timing.ready",
            "combat.victory",
            "cutscene.cue.5",
            "cutscene.end",
            "cutscene.line",
            "cutscene.start",
            "dialogue.advance",
            "dialogue.choice.select",
            "dialogue.close",
            "dialogue.open",
            "dialogue.scroll",
            "dialogue.skip",
            "doc.scroll",
            "door.blocked",
            "door.close",
            "door.locked",
            "door.open",
            "door.try",
            "elevator.floor.select",
            "elevator.menu.cancel",
            "elevator.menu.open",
            "elevator.travel",
            "environment.animation.start",
            "interaction.eye",
            "interaction.hand",
            "interaction.mouth",
            "item.ammo.pickup",
            "item.consume",
            "item.failed",
            "item.pickup",
            "item.success",
            "item.target.select",
            "item.use",
            "item.use.fail",
            "item.use.success",
            "load.fail",
            "monster.attack",
            "monster.attack.strong",
            "monster.death",
            "monster.hurt",
            "monster.move",
            "monster.recover",
            "monster.windup",
            "music.boss",
            "nav.auto",
            "nav.blocked",
            "nav.enter.room",
            "nav.exit.room",
            "nav.exit.sting",
            "nav.stairs.down",
            "nav.stairs.up",
            "nav.step.back",
            "nav.step.forward",
            "nav.turn",
            "nav.turn.around",
            "nav.turn.left",
            "nav.turn.right",
            "navigation.move",
            "object.change",
            "player.health.low",
            "player.hurt",
            "puzzle.clock.step.back",
            "puzzle.clock.step.forward",
            "puzzle.clock.tick",
            "puzzle.close",
            "puzzle.fail",
            "puzzle.gate.switch",
            "puzzle.open",
            "puzzle.paper.drop",
            "puzzle.paper.pickup",
            "puzzle.paper.rotate",
            "puzzle.pearl.place",
            "puzzle.pearl.select",
            "puzzle.phone.correct",
            "puzzle.phone.incorrect",
            "puzzle.phone.key",
            "puzzle.phone.success",
            "puzzle.sand.deselect",
            "puzzle.sand.pour",
            "puzzle.sand.select",
            "puzzle.sand.switch",
            "puzzle.sand.wrong",
            "puzzle.strongbox.damage",
            "puzzle.strongbox.key",
            "puzzle.success",
            "save.checkpoint",
            "save.fail",
            "save.load",
            "save.manual",
            "story.chapter.enter",
            "story.chapter.exit",
            "story.ending",
            "transition.begin",
            "transition.end",
            "ui.back",
            "ui.controls.close",
            "ui.controls.open",
            "ui.firstaid",
            "ui.hover",
            "ui.import.fail",
            "ui.import.open",
            "ui.import.success",
            "ui.interaction.close",
            "ui.interaction.open",
            "ui.interface.change",
            "ui.inventory.close",
            "ui.inventory.examine",
            "ui.inventory.open",
            "ui.inventory.page",
            "ui.inventory.return",
            "ui.inventory.select",
            "ui.keybind.accept",
            "ui.keybind.reject",
            "ui.keybind.reset",
            "ui.keybind.start",
            "ui.language.change",
            "ui.language.close",
            "ui.language.open",
            "ui.launch",
            "ui.map",
            "ui.map.close",
            "ui.map.open",
            "ui.menu.back",
            "ui.menu.continue",
            "ui.menu.new",
            "ui.menu.open",
            "ui.mod.apply",
            "ui.mod.close",
            "ui.mod.disable",
            "ui.mod.enable",
            "ui.mod.open",
            "ui.mod.reorder",
            "ui.mod.toggle",
            "ui.options.close",
            "ui.options.open",
            "ui.pause.close",
            "ui.pause.open",
            "ui.preset.classic",
            "ui.preset.enhanced",
            "ui.select",
            "ui.selector.game.SH1",
            "ui.selector.game.SH2",
            "ui.selector.game.SH3",
            "ui.selector.hover",
            "ui.selector.open",
            "ui.selector.refresh",
            "ui.selector.unavailable",
            "ui.setting.change",
            "ui.slider.change",
            "ui.sound.enabled",
            "ui.soundfont.change",
            "ui.soundfont.fail",
            "ui.soundfont.reset",
            "music.menu",
            "music.normal",
            "music.otherworld",
            "music.sting.lr",
            "music.sting.sh_bgmusic",
            "ambience.menu",
            "ambience.normal",
            "ambience.otherworld",
            "doc.open",
            "doc.close",
            "cutscene.open",
            "cutscene.close",
            "ui.interaction.select.E",
            "ui.interaction.select.H",
            "ui.interaction.select.M",
            "ui.interaction.select.I",
            "world.enter.normal",
            "world.enter.otherworld",
            "world.transition",
        };

        public static string Folder(string root, int game) => game == 0 ? "sh" : game == 1 ? new Orphan2GameRuntime(root).ResourceFolder : "sh3";
        public static string MapPath(string root, int game) => Path.Combine(OverrideConfigurationInitializer.OverrideRoot(root), Folder(root, game), "audio", "audio_map.ini");
        public static string LegacyMapPath(string root, int game) => Path.Combine(root, Folder(root, game), "audio", "audio_map.ini");
        public static string SharedMapPath(string root) => Path.Combine(OverrideConfigurationInitializer.OverrideRoot(root), "shared", "audio", "audio_map.ini");

        public static bool ValidKey(string key) => !string.IsNullOrWhiteSpace(key) && key.All(c => char.IsLetterOrDigit(c) || c == '.' || c == '_' || c == '-');
        public static string ObservedPath(string root, string folder) => Path.Combine(root, "log", folder, "audio_hooks_observed.txt");
        public static void RecordObserved(string root, string folder, IEnumerable<string> keys)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(folder) || folder == "shared") return;
            string path = ObservedPath(root, folder);
            var existing = new HashSet<string>(File.Exists(path) ? File.ReadAllLines(path) : Array.Empty<string>(), StringComparer.Ordinal);
            var added = keys.Where(k => ValidKey(k) && existing.Add(k)).ToArray();
            if (added.Length == 0) return;
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.AppendAllLines(path, added);
        }

        // Only identifier-independent events are placed in generated templates.
        // Exact hooks remain supported by the resolver and documented separately.
        private static readonly HashSet<string> SpecificStaticHooks = new HashSet<string>(StringComparer.Ordinal)
        {
            "ambience.event.10", "cutscene.cue.5",
            "ui.selector.game.SH1", "ui.selector.game.SH2", "ui.selector.game.SH3",
            "ui.interaction.select.E", "ui.interaction.select.H",
            "ui.interaction.select.M", "ui.interaction.select.I"
        };

        public static IEnumerable<string> GenericHooks => StaticHooks.Where(hook => !SpecificStaticHooks.Contains(hook));

        public static int Refresh(string root, int game, Action<string> log = null)
        {
            int added = AudioMapFile.AppendMissing(MapPath(root, game), GenericHooks);
            log?.Invoke("Audio map refreshed: " + MapPath(root, game) + " (" + added + " added)");
            return added;
        }

        public static int RefreshShared(string root)
        {
            return AudioMapFile.AppendMissing(SharedMapPath(root), GenericHooks);
        }

        // Observed and legacy exact keys are useful for the advanced mixer, but
        // are deliberately NOT written into blank templates or refresh output.
        // Permit direct-name samples for documented exact-hook families even
        // before that event has been observed in a playthrough. This only
        // affects mixer discovery, never auto-populated template entries.
        public static bool IsRecognizedDirectHook(string key)
        {
            if (!ValidKey(key)) return false;
            if (StaticHooks.Contains(key)) return true;
            string[] exactPrefixes =
            {
                "voice.", "doc.voice.", "sound.", "interaction.", "item.",
                "door.", "nav.", "navigation.", "environment.animation.",
                "object.change.", "monster.", "combat.", "cutscene.", "puzzle.",
                "elevator.", "story.chapter.", "ui.map.floor.", "ui.slider.change.",
                "ui.interaction.select.", "ui.selector.game."
            };
            return exactPrefixes.Any(prefix => key.StartsWith(prefix, StringComparison.Ordinal));
        }

        public static IEnumerable<string> KnownHooks(string root, int game)
        {
            var keys = new HashSet<string>(StaticHooks, StringComparer.Ordinal);
            foreach (string path in new[] { MapPath(root, game), LegacyMapPath(root, game) })
                foreach (var entry in AudioMapFile.Load(path).Entries)
                    keys.Add(entry.Hook);
            string folder = Folder(root, game);
            string midi = Path.Combine(root, folder, game == 2 ? "volumes/01" : "sfx/mid");
            if (Directory.Exists(midi))
                foreach (string path in Directory.EnumerateFiles(midi, "*.mid"))
                    keys.Add(Path.GetFileNameWithoutExtension(path));
            string observed = ObservedPath(root, folder);
            if (File.Exists(observed))
                foreach (string key in File.ReadLines(observed))
                    if (ValidKey(key)) keys.Add(key);
            return keys;
        }
    }
}
