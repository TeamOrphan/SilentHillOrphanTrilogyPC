# Silent Hill: Orphan Trilogy PC Port — Experimental 0.5.5.1

Cumulative changes since the previous public release, **Experimental 0.3.25 (0.3.2.5)**.

This release introduces experimental controller support across the trilogy, moves PC-specific tutorial text into moddable localization files, and includes numerous interface, puzzle, combat and quality-of-life improvements.

## Controller Support

- Added experimental Xbox and PlayStation controller support through Unity's Input System.
- Added three Controller Input modes: **Automatic**, **Mouse & Keyboard**, and **Gamepad**.
- Automatic mode switches between input devices based on meaningful input. Menus remain accessible from either device regardless of the selected gameplay input mode.
- The right stick controls the virtual cursor; the left stick and D-pad handle movement, navigation and directional selection.
- Both analog sticks can control the cursor during combat.
- Added directional selection of interactable puzzle controls using the left stick and D-pad, while retaining free cursor movement with the right stick.
- Added quick selection of investigation icons, including support for interchangeable interaction layouts.
- Added dedicated controller inputs for inventory, map, menu, reload, first aid and weapon equip/use.
- LT/L2 equips or holsters weapons in Orphan 1 and 2 and cycles available weapons during Orphan 3 combat. X/Square remains an alternate weapon input and serves as Use in the inventory.
- Added configurable controller cursor sensitivity, deadzone and button icon family.
- Added contextual controller navigation for menus, inventory, dialogue and supported puzzles.

### Controller Button Prompts

- Replaced clickable inventory action buttons with controller prompts for Examine, Use and Exit while using a gamepad.
- Replaced eligible Continue and Skip Tutorial/Cutscene buttons with A/Cross and B/Circle prompts in controller mode.
- Added inline controller button graphics to supported tutorial and dialogue text.
- Added **Colored** (default) and **Monochrome** button prompt styles.
- Added Xbox and PlayStation button icon families, with automatic detection and manual selection.
- Added custom prompt graphics and additional selectable icon families through `Overrides/shared/controller/` and enabled mods. Custom families change the displayed icons; controller recognition still depends on the input backend.

## Interface and Quality-of-Life Improvements

- Added the port version indicator to the bottom-right corner of the trilogy launcher.
- Adjusted the Orphan 1 and Orphan 2 HUD layout to keep side controls beside the room rather than moving them to the bottom at narrower aspect ratios.
- Corrected spacing between controller prompts and dialogue action labels.
- Added a confirmation screen when selecting Continue from a game's title screen. It displays the saved character and room/area identifier before loading, with an option to cancel without changing the save.
- Examining an item after choosing the Item interaction on a world object now returns the player to the same contextual inventory, allowing the examined item or another item to be used on the original target.
- Preserved mouse and keyboard controls alongside the new controller input path.

## Localization and Modding

- Moved hardcoded PC-specific tutorial text into editable, bundled localization INI files under `StreamingAssets/DefaultOverrides/`.
- Added separate mouse/keyboard and gamepad tutorial variants.
- Included localized PC tutorial defaults for all six supported languages in Orphan 1 and English in Orphan 2. Other existing language-bank text remains available.
- Added dynamic input placeholders that reflect the current keyboard bindings or controller button prompts.
- Tutorial defaults respect loose localization overrides and enabled mods without overwriting user-authored files.
- Added documentation for controller mappings, custom prompt graphics, localization overrides and audio hooks.

## Silent Hill: Orphan

- Added an adjustable zoomed-in inspection view for the opened safe in `safePuzzle`.
- Added an Inspector control for adjusting the open-safe background crop without editing imported graphics.
- Improved controller navigation and contextual inventory interactions.

## Silent Hill: Orphan 2

- Adjusted input routing in the nameplate puzzle (`puzzleNamePlate`) so eligible direct-action buttons take precedence over overlapping investigation areas. This targets the reported first-entry issue.
- Reworked native dialogue/HUD frame rendering to eliminate visible seams between tiles at fractional display scales.
- Added runtime transparency for small exterior white corner regions without altering the source images or the white interior of the frames.
- Retained existing puzzle-specific keyboard controls.

## Silent Hill: Orphan 3

### Controls and Interface

- Corrected the controller cursor's coordinate conversion so hover detection, interaction hitboxes and visual cursor placement use the same coordinate space.
- Added directional quick selection to the investigation interface.
- Removed the redundant selection rectangle when a native investigation-icon highlight is available.
- Removed the object-name label displayed during ordinary room hovering. Object names appear above the open investigation interface instead.
- Updated elevator floor selection to move the existing highlight directly with the left stick or D-pad rather than displaying a separate virtual cursor.

### Puzzles

- Added dedicated gamepad controls for picking up, moving, dropping and rotating paper puzzle pieces.
- Removed the redundant Confirm button from the paper puzzle; valid final placement completes it automatically.
- Reworked the numerical riddle puzzle layout to fit the localized clue, number display and dial into the available space.
- Added a dedicated digit-entry area, centered number display, Delete action and controller submission shortcut.
- Added localized clue rendering for the pearl-door puzzle, with an Inspector fallback for selecting the imported localization entry if automatic lookup fails.

### Combat

- Added a 0.75-second reload delay when reloading outside combat, with a progress indicator. The existing combat reload behavior is unchanged.
- Added handling to prevent repeated reload requests or invalid ammunition transfers when changing contexts.
- Adjusted vertical placement of regular enemies, including their associated hit regions and effects, to address reports of enemies appearing to float above the floor. This adjustment still requires visual verification across encounters.

## Audio

- Disabled procedural combat radio static by default. It remains available as an optional enhancement.

---

# Experimental 0.5.5.1 — Hotfix

## Bug Fixes

- Addressed cursor flickering and disappearing in the standalone launcher by centralizing system-cursor visibility management.
- Corrected cursor visibility when switching back from controller to mouse and keyboard input.
- Restored the system cursor on application focus loss and when returning to the launcher.
- Moving the mouse in menus now switches back to the system pointer without requiring a click.
- Preserved existing in-game cursor graphics, hit detection and Inspector offsets.

## Default Settings

- Normal World and Otherworld post-processing now default to **Original** (no post-processing) in all three games.
- Selecting the Enhanced preset no longer automatically enables world post-processing for a fresh preferences profile.
- Combat film grain is now disabled by default.
- Procedural combat radio static remains disabled by default.

All optional enhancements remain available. Previously saved profile choices, including choices saved by earlier Enhanced presets, are preserved.

## General

- Updated the launcher version indicator to 0.5.5.1.
- Updated README and controller documentation.

---

## Updating from 0.3.25

- Merge the updated source files and bundled `StreamingAssets/DefaultOverrides/` into the existing project.
- Remove the obsolete `Scripts/Core/PCTutorialLocalization.cs` file (and its associated Unity `.meta` file, if present).
- Preserve the configured scene, existing script metadata, imported game resources, saves, preferences, mods, personal overrides and existing audio dependencies.
- For Unity source builds, install the Input System package and set **Active Input Handling** to **Both** to enable controller support.
- Players updating from 0.5.5 only need the hotfix files; no additional files need to be removed.

## Current Status

- All three games have been played from beginning to end during development, but this release remains experimental.
- Controller compatibility, the latest puzzle and presentation adjustments, and standalone build behavior require further testing.
- The proposed single-active-weak-point change for Orphan 3 Enhanced Combat is not included.
- Original game JARs and extracted game assets are not included. Import your own copies through the launcher.
