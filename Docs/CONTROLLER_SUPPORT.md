# Controller support — experimental 0.5.5.1

Install `com.unity.inputsystem` via Unity Package Manager, select **Both** in Player > Other Settings > Active Input Handling, restart Unity and use the existing configured scene. Do not remove or recreate ScriptBootstrap: its Inspector fields and GUID are unchanged. Keep existing .meta files. No package manifest is overwritten by the overlay.

## Mapping

| Action | Xbox | PlayStation |
| --- | --- | --- |
| Cursor | Right stick | Right stick |
| Navigation | Left stick / D-pad | Left stick / D-pad |
| Combat aim | Either stick | Either stick |
| Puzzle focus / free cursor | Left stick or D-pad / right stick | Left stick or D-pad / right stick |
| Primary / fire / confirm | A | Cross |
| Cancel / secondary | B | Circle |
| Use selected inventory item | X | Square |
| Equip/holster (Orphan 1/2); cycle weapon (Orphan 3 combat) | LT or X | L2 or Square |
| Map | Y | Triangle |
| Inventory | View / Back | Touchpad press / Share |
| Menu | Menu / Start | Options |
| Reload | RB | R1 |
| First aid | LB | L1 |
| Alternate fire (combat) | RT | R2 |

Inventory shows non-clickable Examine, Use and Exit prompts in controller mode. A/Cross examines, X/Square uses, B/Circle exits; the inventory shortcut also closes it where the original inventory toggle is supported. Left stick/D-pad select items; the right stick moves the pointer. Map directional behavior uses existing game handlers. Puzzle directions snap to active controls without activating them; A/Cross selects, the right stick remains free, and either stick moves a carried paper piece in Orphan 3. Menus switch back to the system pointer on meaningful physical mouse movement or a mouse/keyboard button press. Menu navigation uses directional selection of visible controls and the virtual cursor; use bumpers for scrolling when the pointer is over a supported scroll panel. Both sticks drive the same cursor in combat (and while carrying a paper piece), using the stronger displacement rather than summing them. A stick or D-pad held across a context change must return to neutral before issuing a new direction. Orphan 3 retains its native critical timing behavior, including the original lack of an equivalent aim-cancel action.

### Orphan 3 puzzle controls

| Action | Xbox | PlayStation |
| --- | --- | --- |
| Select elevator floor | Left stick / D-pad up or down | Left stick / D-pad up or down |
| Confirm highlighted elevator floor | A | Cross |
| Pick up / drop paper | A | Cross |
| Rotate held paper | RB | R1 |
| Delete code digit / clear phone entry | X | Square |
| Confirm clock, code or pearl puzzle | Y | Triangle |
| Exit puzzle | B | Circle |

The paper puzzle completes on a valid final placement without a separate Confirm button. Right stick remains free and either stick can move a carried piece. The elevator uses a selected row rather than a virtual cursor. Other puzzles retain directional snap and A/Cross activation of individual controls. Mouse and keyboard retain their respective input paths; the numerical puzzle also offers a Delete button and Backspace/Delete.

## Dialogue and interaction selectors

In gamepad mode the Continue button is replaced by an A/Cross prompt. Skip Tutorial/Skip Cutscene is replaced by a B/Circle prompt only where skipping is available. Script choices remain selectable; mouse and keyboard retain their buttons. Directional scrolling (up/down) remains available during dialogue.

While an interaction selector is open, the left stick or D-pad snaps the virtual cursor to the corresponding icon instead of moving or turning the character. A/Cross selects the highlighted action; B/Circle cancels. The right stick still moves the cursor freely. Native selector highlights take precedence over the generic rectangle; a rectangle is retained only for an unavailable native highlight. Disabled actions remain non-actionable, and Down does nothing on three-option selectors.

| Selector layout | Up | Left | Right | Down |
| --- | --- | --- | --- | --- |
| Orphan 1 classic | Eye | Item | Hand | Mouth |
| Orphan 2 classic (or Orphan 3 borrowing it) | Eye | Item | Hand | — |
| Orphan 3 diagonal (or Orphan 2 borrowing it) | Eye | Hand | Item | — |
| Orphan 1 with Orphan 3 interface | Eye | Hand | Item | Mouth |

Examining an inventory item with A/Cross (or the existing mouse/keyboard Examine command) preserves the contextual world target. After the examination, the bag reopens with the examined item selected, and X/Square can attempt to use it on the original target. If the room changes or the target disappears, the contextual return is canceled rather than silently performing standalone use.

## Checkpoint confirmation

Continue on a title screen displays the saved character and room/area identifier before loading. A/Cross confirms; B/Circle cancels. Mouse Continue/Cancel buttons and keyboard confirmation/back remain available. Cancelling does not change the save.

## Settings

Controller Input: Automatic, Mouse & Keyboard, Gamepad. Menus accept both devices. Cursor sensitivity, deadzone and icon family are global preferences. Automatic icon detection uses recognized DualShock-compatible layouts; manually choose PlayStation icons if a compatibility layer presents your controller as Xbox. Touchpad click depends on the recognized device layout; Share/select is the fallback. A standard Input System Gamepad is required; generic joysticks and device-specific remapping are not guaranteed. The native file picker may still require a mouse/keyboard for entering paths. No separate controller rebinding UI is included.

## Prompt appearance and modding

**Button Prompt Style** is a global Controller Settings preference: **Colored** (default) or **Monochrome**. Xbox face buttons use traditional green/red/blue/yellow accents; PlayStation shapes use blue/red/pink/green. Prompt ink is independent of the selected world effects and interface palette. Xbox/PlayStation face graphics, shoulder/trigger labels, and stick prompts are generated by the renderer when an override is absent.

All prompt lookups use enabled mods in their existing priority order, then loose overrides. Place PNGs in:

```text
Overrides/shared/controller/
    Xbox_A.png
    Xbox_A_Mono.png
    PS_X.png
    PS_Triangle_Colored.png
Mods/MyMod/shared/controller/
    Xbox_LT.png
```

The launcher creates the shared controller override folder. No original controller artwork or game graphics are included. Restart the title or return to the launcher after editing prompt assets; applying the mod load order also reloads the prompt catalog. Transparent square PNGs work well for face buttons; wider shoulder/start graphics are supported. PNGs above 2048 pixels per side or 8 MiB are ignored. Keep both styles visually readable at small sizes.

For every stem in the table below, supply `<stem>.png` as the default, optionally `<stem>_Colored.png` and `<stem>_Mono.png`. On each mod/override root, Colored prefers the explicit colored file, then the unsuffixed file. Monochrome prefers the explicit monochrome file, then generates a grayscale copy of the colored or unsuffixed file, preserving transparency. Invalid or missing files fall through; the built-in graphics are always available. Prompt overrides are PC UI art and remain independent of the per-title replacement-graphics option.

| Physical role (also custom family filename stem) | Xbox filename stem | PlayStation filename stem |
| --- | --- | --- |
| South | Xbox_A | PS_X |
| East | Xbox_B | PS_Circle |
| West | Xbox_X | PS_Square |
| North | Xbox_Y | PS_Triangle |
| Select | Xbox_View | PS_Share |
| Start | Xbox_Menu | PS_Options |
| LeftShoulder | Xbox_LB | PS_L1 |
| RightShoulder | Xbox_RB | PS_R1 |
| LeftTrigger | Xbox_LT | PS_L2 |
| RightTrigger | Xbox_RT | PS_R2 |
| LeftStick | Xbox_LS | PS_LS |
| RightStick | Xbox_RS | PS_RS |
| LeftStickPress | Xbox_L3 | PS_L3 |
| RightStickPress | Xbox_R3 | PS_R3 |
| Dpad | Xbox_Dpad | PS_Dpad |
| DpadUp | Xbox_DpadUp | PS_DpadUp |
| DpadRight | Xbox_DpadRight | PS_DpadRight |
| DpadDown | Xbox_DpadDown | PS_DpadDown |
| DpadLeft | Xbox_DpadLeft | PS_DpadLeft |
| Touchpad | Xbox_Touchpad | PS_Touchpad |

### Additional controller families

For a custom icon family, create a named directory under `shared/controller/families/` in Overrides or an enabled mod. For example:

```text
Overrides/shared/controller/families/Switch/
    South.png
    East.png
    West.png
    North.png
    LeftTrigger.png
    South_Mono.png
    labels.ini
```

Use the physical-role stems from the first table column, with the same optional style suffixes. The optional `labels.ini` maps roles to plain-text labels for tooltips and missing custom graphics:

```ini
South = B
East = A
West = Y
North = X
Select = Minus
Start = Plus
LeftShoulder = L
RightShoulder = R
LeftTrigger = ZL
RightTrigger = ZR
```

Select the custom family under **Button Icons** after the launcher discovers it. Missing custom images use generated neutral labeled buttons; labels not provided fall back to Xbox-style labels. This changes presentation only, not the Unity Input System's device mappings. It does not guarantee native Switch/GameCube device recognition; such devices must be exposed as a supported Gamepad, and the selected icon family must match their physical layout.

### Inline tutorial prompts

The existing localization INI placeholders now render controller graphics within supported dialogue, received-item messages, cutscenes and tutorials. Current-world post-processing does not affect them. The same override text resolves to keyboard labels in keyboard mode.

```ini
298 = Press {EquipWeapon} to equip your weapon.
692 = Press {Inventory} to open the inventory. Press {Confirm} to examine or {UseItem} to use an item.
```

`{EquipWeapon}` displays LT/L2 (or the custom equivalent), while `{UseItem}` and legacy `{EquipOrUse}` display X/Square. The keyboard binding remains the shared Equip/Use binding. LT/L2 is ignored in inventory/dialogue/puzzles and does not trigger item use. Orphan 3 retains its native weapon-cycle restriction to combat.

For a specific icon, use a physical-role token such as `{Pad:South}` or `{Pad:LeftTrigger}`. Only localization overrides are formatted; original game strings are unchanged. See [Localization overrides](LOCALIZATION_OVERRIDES.md) for details.

## Hardware acceptance checklist (not yet executed)

- Compile with Both enabled; also verify legacy-only fallback compiles.
- Test Xbox and PlayStation controllers, wired and wireless, including disconnect/reconnect and icon override.
- Test Automatic switching on real button activity, stick drift, both forced modes and menu access from both inputs.
- Test both sticks in combat; left stick/D-pad puzzle snapping and right stick free cursor. Test empty/disabled targets, edge directions, simultaneous A/direction, repeated entry, resized windows, no wrap from a focused control, and no room navigation or keyboard shortcut leaks.
- Test every inventory prompt, pointer selection, opening/closing and all inventory-use contexts.
- In each title, choose a world object’s Item interaction, examine an item, dismiss all pages, then use the same or another item. Repeat with mouse/keyboard, multiple consecutive examinations, items on later inventory pages, and a target that becomes invalid. Check that plain inventory and examinations which change rooms still behave correctly.
- Test reload, first aid, LT/L2 equip and X/Square alternate equip, fire, alternate trigger, timing confirm/cancel, and ammo/health updates in all three games. Verify LT/L2 never triggers Use in inventory or a selected world item in Orphan 3.
- Test all puzzle-specific click, drag, rotate, cancel and confirm paths, including Orphan 3 paper puzzle and Orphan 2 scalpel. Check mouse/keyboard scalpel direction shortcuts remain unchanged.
- Test launcher, menu settings, scrolling, map, documents, dialogue, pause and exit; verify no duplicate click actions.
- Verify A/Cross only advances one dialogue page, B/Circle skips the entire eligible sequence, and non-skippable dialogue shows no Skip prompt. Check received-item messages, both dialogue frames, opening tutorials/cutscenes and mouse/keyboard switching.
- Test every interaction layout, including optional borrowed interfaces, disabled actions, all four directions, simultaneous directional input plus A/Cross, Right stick movement, B/Circle cancellation, and held-stick/D-pad isolation when closing the selector.
- Check cursor position and offsets at multiple resolutions and fullscreen, and mouse/keyboard regressions. Resize through widescreen, 4:3 and square aspect ratios; on Orphan 1/2 the side-HUD layout must remain beside the room, including during combat and puzzle views, with all controls and aim hitboxes aligned.
- Verify tutorial switching in all supported authored languages, personal override priority, and standalone StreamingAssets. Switch input modes while a message is open; confirm inline icons, line wrapping, scroll bounds and correct text on the same page.
- Check colored and monochrome icons in every dialogue frame and inventory; confirm the Skip prompt clears the notebook binding and icon/text pairs remain adjacent. Test custom PNG sizing, grayscale fallback, per-mod precedence, invalid/missing files and custom families/labels. Confirm prompt colors remain unchanged when interface palette or atmosphere preset changes.

Source-only implementation; Unity compilation, frame timing, actual controller recognition and full playthrough are pending.
