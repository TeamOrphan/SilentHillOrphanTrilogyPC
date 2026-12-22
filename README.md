# Silent Hill: Orphan — PC Port

![Version](https://img.shields.io/badge/version-0.5.5.1-orange)
![Unity](https://img.shields.io/badge/Unity-6000.4.11f1-black)
![Status](https://img.shields.io/badge/status-experimental-yellow)
![License](https://img.shields.io/badge/license-CC0%201.0-blue)

An unofficial fan-made PC reconstruction of the **Silent Hill: Orphan** mobile trilogy, originally released for J2ME devices. Built in Unity and C#, the project aims to preserve the original games while making them comfortable to play on modern PCs, with optional audiovisual and gameplay enhancements.

Rather than emulating a mobile phone, the port interprets the original game resources and recreates their behavior in a native Unity runtime.

This port was created with the assistance of ChatGPT.

> **Original game files are required.** No original game JARs or extracted game assets are included. Import your own copies through the launcher.

## Current status

**Experimental 0.5.5.1** — All three campaigns have been played through during development. The port is still a work in progress, and recent changes require further testing. Some visual details, original-script behavior, and platform compatibility may differ from the mobile releases.

| Game | Status |
| --- | --- |
| Silent Hill: Orphan (Mobile) | Playable from beginning to end; ongoing polish |
| Silent Hill: Orphan 2 (Mobile 2) | Playable from beginning to end; ongoing polish |
| Silent Hill: Orphan 3 (Mobile 3) | Playable from beginning to end; ongoing polish |

## Features

- Unified trilogy launcher with built-in JAR importers and an on-screen port version indicator.
- Original rooms, exploration, dialogue, inventory, puzzles, maps, combat and story progression reconstructed from game data.
- Mouse-driven interaction, PC-friendly HUD, customizable keyboard shortcuts, experimental Xbox/PlayStation gamepad input, and windowed/fullscreen display.
- Original six-language localization banks: English, French, German, Italian, Spanish and Portuguese.
- Checkpoints and Continue confirmation showing the saved character and room/area, plus manual saving in Orphan 3 where supported.
- Item examinations return to the same contextual inventory and selected item when the original world target remains available.
- Runtime MIDI synthesis, custom SoundFonts, independent volume controls, and optional replacement music, sound effects and voice acting.
- Classic and Enhanced configuration presets, with individually configurable enhancements.
- Interchangeable interaction interfaces and dialogue frames, plus Game Default, Classic Sepia and Classic Monochrome interface palettes (borrowed graphics require the relevant original game data).
- Expanded first- and second-floor maps for Orphan 1.
- Mod manager, configurable overrides and developer diagnostics.

### Enhanced presentation and combat

| Normal World profiles | Otherworld profiles |
| --- | --- |
| Original | Original |
| Cold Atmosphere | Corruption |
| Desolation | Decay |
| Bleak | Nightmare |

Optional post-processing includes color grading, vignette, bloom, film grain and chromatic aberration. The world presets switch automatically; saturated reds can be preserved in the Normal World. Combat can add film grain and procedural radio static independently of the combat mode. Both world profiles default to Original (no post-processing), even when selecting the Enhanced preset on a fresh preferences profile. Combat film grain and procedural radio static are off by default. Existing saved selections are retained.

Orphan 1 and 2 also offer Enhanced Combat, including moving weak points where supported, two-click critical-hit timing, and an additional point of enemy health. Choose Original, Radial or Shrinking Circle timing visuals. Orphan 3 retains its native critical-hit system with alternative timing displays. Reloading outside combat takes 0.75 seconds.

## Getting started

### Original game data

1. Run the port and select **Import JAR** next to the desired title.
2. Select your original game JAR and import it.
3. Once the game is marked as installed, select it from the launcher.
4. Use **General Options** to configure display, audio and gameplay preferences.

Each game can be installed separately. The Orphan 3 importer currently requires the verified Silent Hill Mobile 3 v1.8.0 JAR. Other JAR revisions may be unsupported.

### Building from source

The current source archive is a Unity source overlay, not a complete standalone executable or Unity project. Existing MeltySynth and SoundFont dependencies are retained rather than replaced by the overlay. See [release packaging](RELEASE_PACKAGING.md) for including them and their licenses in a public release.

1. Create or open a Unity 2D project using **Unity 6000.4.11f1** (Unity 6.4).
2. Merge `Assets/Scripts/` and `Assets/StreamingAssets/DefaultOverrides/` into the project's `Assets/` directory and copy the root license files and `Licenses/` directory beside `Assets/`. Retain existing scene settings and `.meta` files when updating. Do not duplicate scripts in the old `Assets/SilentHill/` directory. When upgrading from 0.3.25, delete the obsolete `Assets/Scripts/Core/PCTutorialLocalization.cs` and its `.meta` file.
3. Keep the existing [MeltySynth](https://github.com/sinshu/meltysynth) installation in `Assets/Plugins/MeltySynth/`. If building from a source-only overlay without dependencies, install a compatible version there.
4. Keep the existing SoundFont in `Assets/StreamingAssets/Audio/TimGM6mb.sf2`. For a source-only overlay without the SoundFont, supply a compatible `.sf2` there or select a custom SoundFont in General Options.
5. Install the Input System package (`com.unity.inputsystem`) in Unity Package Manager. Set Project Settings > Player > Other Settings > Active Input Handling to **Both** and restart Unity when prompted. Legacy-only builds retain mouse and keyboard but do not enable controller support. Use your existing scene and configured `ScriptBootstrap` component when updating, or create an empty GameObject named `GameBootstrap` and attach `ScriptBootstrap` for a new scene. Preserve the original `ScriptBootstrap.cs.meta` when sharing a configured scene so its Inspector settings and script reference remain intact.
6. Enter Play Mode or build the scene for desktop. Import the original JARs from the launcher.

When preparing a new release, update `PortVersion` in `Assets/Scripts/Unity/ScriptBootstrap.Importer.cs` alongside the README version. The launcher displays this source-overlay version (independent of the Unity project's Player Settings version).

For native Unity post-processing with the Built-in Render Pipeline, optionally install `com.unity.postprocessing` and run **Silent Hill > Generate Post-Processing Profiles**. Existing native profiles remain untouched. Use **Silent Hill > Regenerate Default Post-Processing Profiles** to explicitly reset the built-in effects to the revised 0.3.25 defaults. Generated assets remain in `Assets/SilentHill/Resources/SilentHillPostProcessing/`. The port includes a shader fallback when the native stack is unavailable.

## Editor presentation adjustments

The Orphan 1 solved-safe close-up can be tuned in the **GameBootstrap > ScriptBootstrap > Orphan 1 open safe close-up** Inspector section. `Open Safe Source` uses normalized top-left image coordinates (X/Y position, W/H visible fraction); smaller W/H zoom in. Values are read live during Play Mode. To retain a Play Mode adjustment, record the values and apply them again after stopping. The note and its interaction bounds remain in their normal positions.

## Controller support (experimental)

Controller Input is available under Gameplay > Controller Settings. Automatic switches input on meaningful device activity; Mouse & Keyboard and Gamepad lock gameplay input while menus remain accessible from either device. Moving the physical mouse in menus also switches back to the system pointer. Right stick moves the virtual cursor; left stick and D-pad navigate. Both sticks aim during combat. In puzzles, the left stick/D-pad snap to active controls and the right stick moves freely; while carrying a paper piece in Orphan 3, either stick can move it, RB/R1 rotates it, and A/Cross drops it. Elevator floors use direct up/down selection and A/Cross confirmation. Orphan 3 numeric puzzles use X/Square to delete a digit and Y/Triangle to submit; the paper puzzle completes automatically. While an interaction selector is open, left stick/D-pad highlight an action directly; A/Cross selects it. Dialogue uses A/Cross to continue and B/Circle to skip where supported. Controller prompts are inline in tutorials and use Colored (default) or Monochrome graphics. LT/L2 equips or holsters weapons in Orphan 1/2 and cycles weapons in Orphan 3 combat; X/Square is still the alternate and remains Use in inventory. Custom prompt artwork and additional icon families are supported via `Overrides/shared/controller/` and enabled mods. See [controller controls, setup and test checklist](Docs/CONTROLLER_SUPPORT.md). Controller support requires in-engine and hardware testing before it can be considered release-tested.

## Default controls

| Input | Action |
| --- | --- |
| Mouse / left click | Explore, interact, select or attack |
| Right click | Cancel contextual interaction where supported |
| WASD / Arrow keys | Movement, turning and navigation |
| Tab | Inventory |
| E | Equip weapon / use selected item |
| R | Reload |
| F | First aid |
| Q | Map |
| Space | Continue |
| Enter | Confirm |
| Esc | Back / pause / skip where available |
| 1 / 2 / 3 / 4 | Eye / Hand / Mouth / Item interactions, where available |
| P / Shift + P | Next / previous current-world post-processing preset |
| F5 | Manual save in Orphan 3, where permitted |
| F8 | Developer diagnostics |
| F11 | Toggle fullscreen |

Most PC bindings can be changed through Controls. Post-processing cycling requires Enhanced Graphics.

## Modding

Original resources remain separate from modifications. The following folders sit beside `Assets/` in the Editor or beside the executable in a standalone build:

```text
GameData/
  sh/                 # Orphan 1
  sh2/                # Orphan 2
  sh3/                # Orphan 3
Overrides/
  shared/
  sh/
  sh2/
  sh3/
Mods/
  MyMod/
    manifest.json
    sh/
    sh2/
    sh3/
    shared/
```

Enabled mods are searched in load order, followed by loose overrides and original resources. Title-specific audio takes precedence over shared audio. Replacement graphics retain original logical sizes and anchors; restart the title when changing graphics or scripts.

**Audio** — Add WAV, OGG or MP3 files and map them in `Overrides/sh/audio/audio_map.ini` (or the equivalent title/shared folder). Optional gain ranges from 0 to 1; comma-separated files are randomly selected.

```ini
music.normal = normal.ogg
combat.gunshot = shot1.wav, shot2.wav = 0.8
combat.radio.static = static.ogg = 0.35
```

**Localization** — Override individual lines in `Overrides/sh/localization/string_overrides.ini`, using original numeric line identifiers. Optional language-specific files such as `string_overrides_en.ini` are supported. A missing entry falls back to the bundled PC tutorial defaults (where available), then the replacement/original language bank; an empty value intentionally suppresses it. The bundled defaults are editable INIs under `Assets/StreamingAssets/DefaultOverrides/` (in a player build, the game data directory’s `StreamingAssets/DefaultOverrides/`). Enabled mod and loose override entries take priority. See [localization overrides](Docs/LOCALIZATION_OVERRIDES.md) for key placeholders and precedence.

```ini
298 = Press {EquipOrUse} to equip your weapon.
```

**Post-processing** — Customize or add profiles in `Overrides/shared/display/post_processing.ini`, with per-title or mod-specific overrides.

```ini
[NormalWorld.Frozen]
Name = Frozen
Temperature = -35
Saturation = -60
Contrast = 5
FilmGrain = 0.15
```

The launcher generates missing configuration templates without overwriting existing files. String override files start empty. See the [audio hook catalog](Docs/AUDIO_HOOK_CATALOG.md) and [source index](Docs/AUDIO_HOOK_SOURCE_INDEX.md) for modding reference.

The JAR importers and runtime resource decoders are implemented in C#. Python, development test fixtures, and external extractors are not required.

## Documentation and development

Bug reports are welcome. Include the port version, game, character, room or area ID (available through F8), steps to reproduce, enhancement settings, and relevant logs or screenshots. Do not upload original JARs, extracted copyrighted assets or personal files with reports.

## License

The original source code, documentation, shaders and other original materials created for this port are dedicated to the public domain under [CC0 1.0 Universal](https://creativecommons.org/publicdomain/zero/1.0/), to the extent the contributors hold the necessary rights. You may use, modify and redistribute these materials, including commercially, without requiring attribution under copyright.

This dedication does not extend to third-party dependencies, Unity, original Silent Hill content, trademarks, or other material owned by third parties. See [LICENSE](LICENSE) and [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).

## Credits and disclaimer

- **Konami and the original development teams** — the Silent Hill series, original mobile games and their assets (not included in the repository).
- **MeltySynth by sinshu (Nobuaki Tanaka)** — runtime SoundFont MIDI synthesis, MIT ([repository and license](https://github.com/sinshu/meltysynth)).
- **TimGM6mb by Tim Brechbill and David Bolton** — General MIDI SoundFont, GPL v2 (see [third-party notices](THIRD_PARTY_NOTICES.md)).

This is an unofficial fan project, not affiliated with, sponsored by, or endorsed by Konami. Silent Hill and the original games' intellectual property remain the property of their respective rights holders. The project does not distribute the original game data. Third-party dependencies and artwork retain their respective licenses; no license to original game content is granted by this repository.
