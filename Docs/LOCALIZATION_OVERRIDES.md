# Localization overrides and PC tutorials

The PC tutorial text previously embedded in `PCTutorialLocalization.cs` is now authored in UTF-8 INI files. Original localization identifiers, language banks, script operands and voice hooks are unchanged.

## Shipped defaults

The source overlay includes `Assets/StreamingAssets/DefaultOverrides/sh/localization/string_overrides_{language}.ini` for `en`, `de`, `es`, `fr`, `it` and `pt` (IDs 298 and 688–699), plus `Assets/StreamingAssets/DefaultOverrides/sh2/localization/string_overrides_en.ini` (IDs 001–011 and 419–420). There are no newly authored Orphan 3 tutorials or other Orphan 2 translations in this update. Unity copies StreamingAssets into desktop player builds automatically; keep that directory in the release.

## Personal and mod overrides

Use `Overrides/sh/localization/string_overrides.ini` or `string_overrides_en.ini` (replace `sh` with `sh2` or `sh3` for the other titles). Enabled mods may use the same title-relative paths. Copy only the entries you wish to change; no need to copy the entire shipped file. The launcher still generates empty general-purpose override files and does not write or merge tutorial text into user files.

Example:

```ini
298 = Click the weapon button or press {EquipOrUse}.
698 = Aim with the mouse. Press {Reload} to reload.\nLeft-click to fire.
```

The lookup is per identifier:

1. Enabled mods, in existing load order; language-specific file before general within each mod.
2. Loose `Overrides/`; language-specific file before general.
3. Bundled `StreamingAssets/DefaultOverrides/`; language-specific file before general.
4. Existing replacement or original localization bank.

An explicit empty value (`298 =`) wins over later sources. Missing or invalid entries fall through. The original three-digit decimal identifier syntax, comments, UTF-8 and `\n`, `\r`, `\\` escapes remain supported. Unknown brace placeholders remain literal. To use the original mobile tutorial for a particular title/language, remove or rename its bundled default INI (and remove any matching personal overrides). If a default file is missing, the original/replacement bank is used; no hardcoded tutorial is retained.

## Controller-specific tutorial variants

Each shipped keyboard tutorial file has a matching `string_overrides_{language}_gamepad.ini` variant. In controller mode, each source is searched in this order: language-specific gamepad, general `string_overrides_gamepad.ini`, language-specific standard, general standard. The existing priority between mods, loose overrides and bundled defaults is unchanged. In keyboard mode, gamepad variants are ignored. To restore the original mobile tutorials, remove both bundled variants for the language.

Additional case-sensitive placeholders: `{PrimaryClick}`, `{SecondaryClick}`, `{Cursor}`, `{Menu}`, `{FireTrigger}`. Existing action placeholders display their mapped controller labels where supported. Variants are recommended when wording differs by device.

## Inline controller graphics (0.5.3)

In dialogue and tutorial displays, supported action placeholders render as inline icons using the active controller icon family and Colored/Monochrome setting. The formatter re-resolves the displayed localization ID when input changes, so the same open message can switch back to keyboard text. Original localization banks, interpreter text, logs and voice identifiers are not changed. Non-dialogue UI and script consumers still receive plain binding labels.

Use action-specific `{EquipWeapon}` (LT/L2), `{UseItem}` (X/Square), and the existing `{EquipOrUse}` (X/Square, still the alternate equip button). All three use the same customizable Equip/Use keyboard binding in mouse/keyboard mode. Other mapped actions include `{Inventory}`, `{Reload}`, `{FirstAid}`, `{Map}`, `{Continue}`, `{Confirm}`, `{Back}`, `{PrimaryClick}`, `{SecondaryClick}`, `{Cursor}`, `{Menu}`, `{FireTrigger}` and the four direction placeholders.

Explicit physical controls are supported as `{Pad:South}`, `{Pad:LeftTrigger}`, etc. Use the role names in [Controller support](CONTROLLER_SUPPORT.md#prompt-appearance-and-modding). These resolve to the corresponding keyboard action labels where one exists; unassigned physical controls retain a plain control label. Prefer action placeholders in cross-device tutorials.

## Dynamic key bindings

The following case-sensitive placeholders are expanded using the current PC bindings when an override is resolved. Primary and alternate bindings are displayed when configured. The formatter is available to overrides for all three games, including the shipped defaults. Original bank entries are not expanded.

`{Inventory}`, `{EquipOrUse}`, `{Reload}`, `{FirstAid}`, `{Map}`, `{Up}`, `{Right}`, `{Down}`, `{Left}`, `{Continue}`, `{Confirm}`, `{Back}`, `{Eye}`, `{Hand}`, `{Mouth}`, `{ItemInteraction}`, `{PageUp}`, `{PageDown}`, `{Home}`, `{End}`, `{Fullscreen}`, `{AtmospherePreset}`.

Restart the title after editing an INI or changing the enabled mod order. Orphan 1/2 also reload string files on language selection; Orphan 3's language setting continues to apply at the next launch. No save format changes are required.

## Upgrade from 0.3.25

Merge both `Assets/Scripts/` and `Assets/StreamingAssets/DefaultOverrides/` into the existing Unity project, retaining existing `.meta` files, configured scene, and audio dependencies. Delete `Assets/Scripts/Core/PCTutorialLocalization.cs` (and its associated `.meta`) using Unity's Project window. The old class is no longer referenced. Keep existing `Overrides/` files untouched. The shipped INIs are defaults, so custom user edits belong in `Overrides/` to survive updates.

## Playtest checklist

- Start Orphan 1 in each of the six languages and view the opening tutorial and first combat reminder.
- Verify Orphan 2 English tutorials; confirm other languages continue to use their existing banks.
- Change a primary/alternate binding and revisit a tutorial; confirm the displayed binding updates.
- Set a loose general override, a language-specific override, an empty override and a mod override for ID 298; verify priority in each case.
- Verify an Orphan 3 override with a key placeholder and check that its original text is unchanged when no override exists.
- Build a standalone player and confirm the default INIs are in the player's StreamingAssets directory.
