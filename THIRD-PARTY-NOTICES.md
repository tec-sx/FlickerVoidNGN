# Third-party notices

FlickerVoid Engine includes code adapted from the open-source projects below. Each adapted file keeps its original copyright header.

## Poly Haven HDRIs

https://polyhaven.com (`quarry_01`, `moonless_golf` and `venice_sunset`, the 1k HDRIs as mirrored in three.js's examples)

Used in: `Source/Engine/Graphics/Content/Reflections/*.jpg` (Quarry, Moonless Golf, Venice Sunset), tonemapped to 1024 by 512 JPEGs, which moods name as the world glossy surfaces reflect (`LightingMood.Reflection`).

Released under [CC0 1.0](https://creativecommons.org/publicdomain/zero/1.0/legalcode) (public domain).

## Material Symbols (Google Material Design Icons)

https://github.com/google/material-design-icons

Used in: `Source/Editor/Core/Icons/*.png`, the Rounded filled glyphs `lightbulb`, `highlight`, `videocam` and `blur_on`, rasterised to 64 px white PNGs.

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0), Copyright Google LLC.

## Lucide

https://lucide.dev (v1.81.0)

Used in: `Source/Editor/LucideIcons.cs` (the editor's icons, their paths copied by `icons.py` from `lucide-static`). Lucide is licensed under the [ISC License](https://github.com/lucide-icons/lucide/blob/main/LICENSE), Copyright Lucide Contributors; the icons it took from Feather are MIT, Copyright Cole Bemis.

## Avalonia

https://github.com/AvaloniaUI/Avalonia (12.1.6)

Used in: `Source/Editor/Themes/EditorTheme.axaml` (the window decorations' control theme, adapted from the Fluent theme's so no title is drawn over the top bar). Avalonia is licensed under the [MIT License](https://github.com/AvaloniaUI/Avalonia/blob/master/licence.md), Copyright The Avalonia Project.

## Inter

https://rsms.me/inter (through the `Avalonia.Fonts.Inter` package, MIT)

Used in: the editor's text (`Source/Editor/Program.cs`, `WithInterFont`). Inter is licensed under the [SIL Open Font License 1.1](https://openfontlicense.org), Copyright the Inter Project Authors.

## Simple Icons

https://simpleicons.org (v9.21.0)

Used in: `Source/Editor/LucideIcons.cs` (the Visual Studio logo of the editor's Open in Visual Studio button). Simple Icons are released under CC0 1.0 Universal; the logo is a trademark of Microsoft, used only to name the program the button opens.

## NVIDIA DLSS SDK

https://github.com/NVIDIA/DLSS (v310.9.16)

Used in: `Source/Native/Dlss` (the engine's DLSS library links the SDK's NGX static library, and NVIDIA's DLSS and Ray Reconstruction runtimes are copied beside programs). Nothing of the SDK is in this repository: the library's build scripts fetch it under the NVIDIA RTX SDKs license (the SDK's `LICENSE.txt`). A game that ships with DLSS must attribute it and show the NVIDIA marks on its splash screen, in its about box and in its credits (the license's exhibit, section 7.1 (b)).

## meshoptimizer

https://github.com/zeux/meshoptimizer (v1.2)

Used in: `Source/Native/MeshOptimizer` and `Source/Tools/Builder/Models` (the builder's simplified levels of detail call its C interface). Nothing of it is in this repository: the build scripts fetch and build it. Licensed under the [MIT License](https://opensource.org/licenses/MIT), Copyright (c) Arseny Kapoulkine.

## hextile-demo

https://github.com/mmikk/hextile-demo

Used in: `Source/Extensions/World/Terrain/Content/Masters/HexTiling.hlsli` (the ground's paintings scattered in hexagons, ported from `hextiling.h` without the hexagons' turns). Licensed under the [MIT License](https://github.com/mmikk/hextile-demo/blob/main/LICENSE), Copyright (c) 2022 mmikk.

## Hydraulic-Erosion

https://github.com/SebLague/Hydraulic-Erosion

Used in: `Source/Extensions/World/Terrain/Brushes/Erosion.cs` (the terrain's erosion brush, ported from `Erosion.cs` with the ground's own measure and under a brush). Licensed under the [MIT License](https://github.com/SebLague/Hydraulic-Erosion/blob/master/LICENSE), Copyright (c) 2019 Sebastian Lague.

## ez-tree

https://github.com/dgreenheck/ez-tree

Used in: `Source/Extensions/World/Foliage/Growing/PlantGrower.cs` (how a branch wanders, narrows, is pulled and bears children, ported from `tree.js` with a crown's outline, a trunk's flare and a seed for every branch). Licensed under the [MIT License](https://github.com/dgreenheck/ez-tree/blob/main/LICENSE), Copyright (c) 2024 Daniel Greenheck.

## NVorbis

`Source/Engine/Sound` decodes Ogg Vorbis files through the NVorbis package.

- Source: https://github.com/NVorbis/NVorbis
- Licence: MIT
- Copyright (c) Andrew Ward


## Steam Audio

https://github.com/ValveSoftware/steam-audio (v4.6.1), Copyright (c) Valve Corporation

Used in: `Source/Engine/Sound` (a thin binding to its C API for head-related 3D sound) and `Source/Native/SteamAudio` (the build script fetches Valve's release and copies `phonon` beside programs). Nothing of it is in this repository. Licence: Apache 2.0.


## Waterways and WebGL Water

https://github.com/Arnklit/Waterways, Copyright (c) 2021 Kasper Arnklit Frandsen, and https://github.com/evanw/webgl-water, Copyright (c) 2011 Evan Wallace

Used in: `Source/Engine/Graphics/Content/WaterSurface.hlsl` (a painting carried by the flow in two fading turns, after Waterways) and `Source/Engine/Graphics/Content/Caustics.hlsl` (light gathered by how small the patch it falls on gets, after WebGL Water). Both are licensed under the [MIT License](https://opensource.org/licenses/MIT); nothing of them was copied as it stands.

## CMAA2 (Conservative Morphological Anti-Aliasing 2)

https://github.com/GameTechDev/CMAA2

Used in: `Source/Engine/Graphics/Content/Cmaa2.hlsl`, a port of `CMAA2.hlsl` for one sample a pixel at its default quality (edges with local contrast adaptation, the simple shapes, the Z shapes with their line lengths, the linked lists of blended colours and their weights). Changed: the working memory is one buffer, the group count of the indirect dispatch is counted with the candidates, the last step is a draw into the output, and the paths for MSAA, HDR colours and the other quality presets are not ported.

Licensed under the [Apache License 2.0](https://www.apache.org/licenses/LICENSE-2.0), Copyright (c) 2018 Intel Corporation.

## Slug

https://github.com/EricLengyel/Slug, Copyright 2017 Eric Lengyel

Used in: `Source/Framework/Interface/Painting/Content/Paint.hlsl` (how much of a pixel an outline covers, from its curves alone: the root code, the solver and the two rays' weights, adapted from the reference shaders) and `Source/Framework/Interface/Painting/Outlines/OutlineTable.cs` (the curves sorted into bands). The shaders are licensed under the [MIT License](https://opensource.org/licenses/MIT); the algorithm's patent was dedicated to the public domain in 2026.

## NoesisGUI

https://www.noesisengine.com (v4.0.1, through the `Noesis.GUI` package), Copyright (c) Noesis Technologies S.L.

Used in: `Source/Framework/Interface/UI` (the Framework's interface: its views, layout, bindings and drawing through the Engine's opening for libraries with their own Vulkan code) and the programs built on it. A commercial licence; the Indie licence covers this project below its revenue threshold. Its name and key are read from the `NOESIS_LICENSE_NAME` and `NOESIS_LICENSE_KEY` environment variables; without them Noesis runs as an evaluation, which stops drawing ten minutes into a session.

## Dear ImGui and Hexa.NET.ImGui

`Source/Extensions/Interface/Debug` draw the debug page with Dear ImGui through the Hexa.NET.ImGui package, which ships its native `cimgui` library.

- Source: https://github.com/ocornut/imgui and https://github.com/HexaEngine/Hexa.NET.ImGui
- Licence: MIT
- Copyright (c) 2014-2025 Omar Cornut; Copyright (c) 2024 Juna Meinhold

## Glitch Goblin and Rajdhani (fonts)

Glitch Goblin by GGBotNet and Rajdhani by the Indian Type Foundry (Copyright (c) 2014), both under the SIL Open Font License 1.1; the licence texts are beside the fonts.

Used in: `Source/Kits/Interface/Views/Fonts`; Rajdhani also in `Tests/Framework/Interface/UI/Assets/Fonts` (the interface tests' text) and `Samples/Courtyard/Interface/Fonts` (the courtyard's notes, marker and portrait).

## Lucide (line icons)

https://lucide.dev (`lucide-static` 1.85.0)

Used in: `Source/Kits/Interface/Views/Themes/Icons.xaml`, the `Line.*` geometries (their path data copied by `make_icons.py`, kept in the project's shared files under `game-ui-noesis/menus/mock`). Lucide is licensed under the ISC License; the icons it took from Feather (among those used here: check, the chevrons, lock, log-out, minus, plus, power, x, target, navigation, calendar, clock, compass, info, search, monitor, trash, zoom-in and zoom-out) are under the MIT License.

```
ISC License

Copyright (c) 2026 Lucide Icons and Contributors

Permission to use, copy, modify, and/or distribute this software for any
purpose with or without fee is hereby granted, provided that the above
copyright notice and this permission notice appear in all copies.

THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.
```

```
The MIT License (MIT) (for the icons derived from Feather)

Copyright (c) 2013-present Cole Bemis

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## game-icons.net (picture icons)

https://game-icons.net, under the [Creative Commons Attribution 3.0 Unported licence](https://creativecommons.org/licenses/by/3.0/) (CC BY 3.0).

Used in: `Source/Kits/Interface/Views/Themes/Icons.xaml`, the `Picture.*` geometries. Their path data was rewritten for XAML by `make_icons.py` (every command spelled out, numbers rounded to three places); the shapes are otherwise unchanged. The icons, by author (the game-icons.net names):

- Lorc: awareness, footprint, radar-sweep, barefoot, hood, snatch, domino-mask, backstab, lips, beer-stein, poker-hand, crown, conversation, owl, rose, terror, fox-head, magnifying-glass, drama-masks, brain, raven, lantern-flame.
- Delapouite: lockpicks, extra-vision, lock-picking, liar, cyber-eye, invisible, night-vision, coins, shaking-hands, megaphone, night-sleep, cigar, finger-print, spy, think, rat, billed-cap, wallet, wine-bottle.
- Sbed: key, clover.
- Skoll: talk, pocket-watch.
- DarkZaitzev: robber-hand, smoke-bomb.

A shipped game credits them where it credits the rest, as the licence asks: the authors' names, game-icons.net and the licence.

## Jolt Physics

https://github.com/jrouwe/JoltPhysics

Used in: `Source/Extensions/World/Vehicles/Boats/BoatDriver.cs` (how the samples' boat is driven: one impulse a step at the propeller, forward and aside, only while it is under water).

Licensed under the MIT License:

Copyright 2021 Jorrit Rouwe

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the "Software"), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
