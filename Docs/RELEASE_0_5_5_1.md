# Experimental 0.5.5.1 — cursor and atmosphere hotfix

Focused patch against the 0.5.5 source overlay. Merge into the existing project; keep the configured scene, script metadata, original game installations, packages, plugins, preferences, mods and overrides. No original game content or new dependencies are included.

## Changes

- Centralize system-cursor visibility at the end of each IMGUI repaint. Remove the temporary show/hide cycle used by the virtual controller pointer and restore the system pointer when returning to mouse/keyboard menus.
- Mouse movement in menus and confirmation screens can reclaim the pointer without requiring a click. Ignore sub-two-pixel frame-to-frame movement; existing gameplay input modes and cursor coordinate transforms are unchanged.
- Preserve in-room custom cursors, including chalk/crayon sprites, Orphan 3 cursor offsets, combat reticles and elevator row selection. Restore the system pointer on loss of application focus, session disable or return to the launcher.
- Normal World and Otherworld default to Original (no post-processing) in all three games. Applying Enhanced for the first time no longer selects Cold Atmosphere or Corruption automatically.
- Combat film grain defaults to Off, including the first toggle action. Procedural combat radio static remains Off by default. No changes to the actual profile library, override resolution, mod support or Enhanced Graphics/Audio master switches.
- Retain all stored per-game settings, including any profile selected automatically by an older Enhanced preset; older preferences do not distinguish those values from a manual user choice. Players can set both world profiles to Original and combat effects to Off in the options.
- Launcher version and README updated to 0.5.5.1.

## Verification

Source-level checks only. Unity compilation and standalone/hardware tests remain pending.

1. Build the standalone player using the existing Unity scene and Active Input Handling set to Both. Start without a controller; move the mouse around the launcher, General Options, mod manager and importer. The OS cursor should remain visible without flashing.
2. Connect a controller. Use buttons and sticks to navigate; the OS cursor should hide and the virtual pointer should remain steady. Move the physical mouse more than two pixels in a menu or press a mouse/keyboard button; ensure the OS pointer comes back. Repeat after disconnecting, alt-tabbing, resizing and switching fullscreen/windowed mode.
3. Start and return from each game. Test custom sprites in exploration, puzzles, bag views, combat and menu transitions. Verify mouse and controller hit tests and existing Inspector offsets; no duplicate virtual pointer. In Orphan 3's elevator, only the selected floor should highlight.
4. On a test preference profile with no saved atmosphere settings, check both worlds and Combat Film Grain for each game. Select Enhanced: both worlds should still read Original, Combat Film Grain and Combat Radio Static should still read Off. Verify combat and normal/otherworld views render without post-processing.
5. Toggle film grain and radio static individually, select different profiles and restart. Verify choices persist, world switching respects the selected profiles, and the Classic/Enhanced preset does not overwrite them.
6. Verify launcher version 0.5.5.1 and repeat basic mouse-only checks on a legacy-only input build if supported.

The separate proposed Orphan 3 Enhanced Combat weak-point behavior change is not included.
