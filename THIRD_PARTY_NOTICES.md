# Third-party notices

CC0-1.0 applies only to original port code, documentation, shaders and other materials to the extent the project's contributors have the rights to dedicate them. It does not apply to third-party content, including the following. Original Silent Hill game files and extracted original assets must not be included in the repository or releases.

## MeltySynth — MIT

Installed location: `Assets/Plugins/MeltySynth/`. The upstream project is [sinshu/meltysynth](https://github.com/sinshu/meltysynth). The MIT notice (including C# Synth, TinySoundFont and SFZero credits) is reproduced in [Licenses/MeltySynth-MIT.txt](Licenses/MeltySynth-MIT.txt). Compare with the license of the exact installed version before release; preserve any additional notices shipped with it. The reviewed 0.3.25 build includes MeltySynth version 2.4.1.

## TimGM6mb — GPL-2.0-only

Installed location: `Assets/StreamingAssets/Audio/TimGM6mb.sf2`. Copyright 2004 Tim Brechbill; 2010 David Bolton (as recorded in the Debian copyright record). See [GPL v2](Licenses/TimGM6mb-GPL-2.0.txt) and [Debian copyright record](Licenses/TimGM6mb-COPYRIGHT.txt). The SoundFont is a separately loadable, replaceable resource, not part of the CC0 dedication.

Upstream/source references:
- https://packages.debian.org/source/stable/timgm6mb-soundfont
- https://github.com/musescore/musescore-old/commit/90c33ef9d87b3f5ff92efd3b07d89eb455fb1fef

The reference Debian package 1.3-5 contains `TimGM6mb.sf2` with SHA-256 `c5378b62028c920cb11e4803327983fee2f2cdff5dc89c708e39da417e51c854`. The SoundFont in the maintainer’s reviewed 0.3.25 Assets upload matches this SHA-256 exactly. Verify any future replacement copy separately. Distribute the complete corresponding source in its preferred editable form (the unmodified editable SF2 if that is the preferred form; otherwise include any required upstream source materials), under GPL v2. For downloadable releases provide equivalent access to that source alongside the binary distribution; a reference link alone is not a substitute for making required source available. See [RELEASE_PACKAGING.md](RELEASE_PACKAGING.md).

## Liberation Sans — SIL Open Font License 1.1 (OFL-1.1)

Liberation Sans, version 2.00.1, is embedded in the Unity player resources of the reviewed 0.3.25 build.

Digitized data copyright (c) 2010 Google Corporation, with Reserved Font Names Arimo, Tinos and Cousine. Copyright (c) 2012 Red Hat, Inc., with Reserved Font Name Liberation. Typeface designer: Steve Matteson.

The font remains licensed under the SIL Open Font License, version 1.1. It may be bundled and embedded with software under the conditions of that license, including preservation of copyright and license notices. It may not be sold by itself. See the complete [Liberation Sans license](Licenses/LiberationSans-OFL-1.1.txt) and the [upstream license](https://github.com/liberationfonts/liberation-fonts/blob/main/LICENSE).

## Perfect DOS VGA 437 — Author's freeware terms (verification pending)

Perfect DOS VGA 437, version 1.0 (2003), by Zeh Fernando, is embedded in the Unity player resources of the reviewed 0.3.25 build. It is a third-party typeface, not an original Silent Hill asset or part of the port's CC0 dedication.

The author identifies the font in [Revisiting VGA fonts](https://zehfernando.com/2015/revisiting-vga-fonts/) and links to its [DaFont distribution](https://www.dafont.com/perfect-dos-vga-437.font). A [secondary license reference](https://bitfonts.com/fonts/perfect-dos-vga-437) reports that the author's original readme permits use in games and redistribution but prohibits selling the font itself.

The original license/readme accompanying this exact font version has not yet been verified. Before distributing a build containing the font, obtain and retain that original notice (for example, as `Licenses/PerfectDOSVGA437-LICENSE.txt`) and confirm the applicable terms. If the notice or permission cannot be established, omit or replace the font before distribution. This summary is not a substitute for the author's license.

## Unity Input System — Unity Companion License

Controller support optionally compiles against the Unity Input System package (`com.unity.inputsystem`). Install it through Unity Package Manager; the source overlay does not redistribute the package. See the [official package repository](https://github.com/Unity-Technologies/InputSystem) and its license. Retain the LICENSE and any third-party notices for the exact installed package version when distributing a player. The installed version has not been verified in this source-only environment. The package is not covered by the port’s CC0 dedication.

## Unity and original games

Unity and Unity packages, including the post-processing stack, remain subject to their own terms and included third-party notices. Standalone builds also include Unity-provided runtime components, including Mono and, on Windows where applicable, Microsoft graphics and storage runtime components. Retain the notices and redistribution terms applicable to the versions shipped by Unity. Silent Hill, game assets and trademarks remain the property of Konami and their respective rights holders. No rights to them are granted by CC0. This project is unofficial and not affiliated with or endorsed by Konami.
