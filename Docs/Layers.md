# Layers

What each part of the engine may know, so the engine stays free of any one game and kits can be copied into games and updated one at a time (owner, 2026-12-06 and 2026-12-07). The tree they follow is [Tree](Tree.md). `Layers.json` at the repository's root places every project, and the architecture test (`Tests/Architecture`) fails the build when a reference crosses a layer the wrong way.

```mermaid
flowchart TB
  G["<b>The game</b><br/>scenes, content, story, tags, a little C#"]
  K["<b>Kits</b><br/>tree levels 4 and 5: the kind of game<br/>copied into the game, owned there"]
  C["<b>Core</b><br/>tree levels 1 to 3: the nine nodes, mechanisms only"]
  F["<b>Foundation</b><br/>off the tree: entities, files, saves, GPU, physics"]
  G --> K --> C --> F
```

## What each layer may know

| Layer | May use | Must not know | Projects today |
|---|---|---|---|
| Foundation | Itself | The tree | `Runtime`, `Gameplay`, `Platform`, `Graphics`, `Graphics.Vulkan`, `Physics` |
| Core | Foundation, core | Anything a player could name: item, quest, door, health | `Hosting`, `Debug`, `Ui`, `Flow`, `Characters`, `Ai`, `Creations`, `Rendering`, `Animation`, `Audio`, `Cameras` |
| Kits | Foundation, core, the kits their kit needs | The game tree; kits they do not need | Kit material, below |
| The game | Everything | Nothing forbidden | Bleeders |

The engine's repository has three more columns beside them:

| Layer | May use | Projects |
|---|---|---|
| Tools | Foundation, core, tools | `Builder`, `Generators`, `ShaderCompiler`, the architecture test |
| Editor | Foundation, core, tools, editor | `Shell`, `Core`, `Assets`, `Persistence`. Kit tools reach the editor through its tools API; the editor never names a kit |
| Program | Foundation, core, kits, tools | The samples and the benchmarks: programs on top of the engine, as a game is |

A test project (`Tests/X/Name.Tests.csproj`) sits with the project it tests (`Source/X/Name.csproj`) and may also use tools.

**Foundation** serves every node and is met by nobody: entities and systems, scene files, saves, localisation, content loading, the graphics device, the window and input devices, physics. The rules vocabulary (tags, facts, conditions, effects, requirements) is foundation because scenes and saves need it; the Narrative core runs it. `Platform` holds the Input node's maps, actions and contexts beside the window, which every layer may use from there.

**Core** is the root `Game` (`Hosting`, which runs a game in a window, and `Debug`'s development panels) and the nine nodes of [Tree](Tree.md). `Creations` is core: the parts of creations (kinds, spawning under a placed entity, patching by part id) carry character bodies as well as buildings and vehicles. Its door parts are Objects material.

## Engine or kit

The tree's depth decides by default: levels 1 to 3 are core, deeper is a kit. When in doubt, three questions:

1. Does it name something the player could name? (item, quest, door, fame)
2. Would a different kind of game want it different? (a shooter, a racer, Pacman)
3. Is it code you expect to open while making a game?

Any yes makes it a kit; three noes make it engine. A mixed feature is split: **the mechanism goes down, the name stays up.** Named areas of space are engine; places nested three deep with recipes are a kit's; "Slums" is the game's.

## Kits

A kit adds one whole system to a game: its rules, its files and its editor tools. It is what one discipline designs as one piece: a UI designer designs menus, HUD and hub together, so the interface is one kit, not a patchwork of screens. Inside a kit, each feature is a folder (`Objects/Doors`, `Objects/Vehicles`).

| Kit | Node | Holds | Needs | Kit material today |
|---|---|---|---|---|
| **Interface** | Interface | Menus (main, pause), HUD, hub, key prompts, theme | Protagonist, Objects, Environment, Narrative | Bleeders' `Interface` |
| **Controls** | Input, Protagonist | Point and click, walking, driving, the camera's pointer, the highlight of what can be used | Objects | Bleeders' `Protagonist/Control` |
| **Protagonist** | Protagonist | Identity (stats, standing), possessions (inventory, gear, keys), abilities (checks, perks, lockpicking) | Objects | `Attributes`, `Abilities`, `Inventory` |
| **Environment** | World | Places and the planner, buildings, foliage, maps | Objects | `Buildings`, `Foliage`, `Maps`, the building creator |
| **Objects** | World | Interaction, props, vehicles, items in the world, doors and locks, the scanner | Nothing | `Interaction`, `Props`, `Vehicles`, `Creations`' door parts, the prop and vehicle creators |
| **Society** | World | Residents and their behaviour, senses, character roles (Main, Supporting, Crowd) and prototypes, organisations | Objects | `Ai`'s senses, `Animation`'s named style presets and prototype kinds |
| **Narrative** | Narrative | Dialogue, quests, lore | Nothing | `Story`, `Dialogue` |
| **Presentation** | Presentation | A look, a music set, camera rigs | Nothing | Content only |

Objects is the base: interaction lives there and most kits need it. Needs point one way, never in a circle.

- **Engine kits** live in the engine's `Kits`, are copied into each game and owned there. They must pass "would another game use this with different data?" and never name anything of the game tree.
- **A game's own kits** live only in that game and may know its tree. One is promoted to an engine kit when a second game wants it.

### How kits stay apart

- **Kits talk through the engine**: events, components, tags and facts. The Objects kit sends "a toggle was blocked by a lock"; the Protagonist kit, which holds keys and lockpicking, hears it. Neither names the other.
- **A kit uses another kit only when it needs it**, declared, one way.
- **The core never names a kit.** A kit adds its components and systems to the game; nothing has to opt in.
- **A kit reads tag branches, not tags.** It declares `Place`, never `Place.Urban.Downtown`.

## The check

`Layers.json` lists the layers (what each may use), the eight kits (their nodes and needs), every project of `FlickerVoidNGN.slnx` and `Samples/FlickerVoid.Samples.slnx` with its layer, node and kit, and the known crossings. `Tests/Architecture` reads the solutions and each project file's own `ProjectReference` items as plain XML, without MSBuild, and fails when:

- a project in a solution has no place, or a place names a project no solution lists;
- a place names a layer or kit the map does not define, or a kit layer's project has no kit;
- a reference points to a layer its project's layer may not use;
- a project of one kit uses a project of a kit its kit does not need;
- a kit needs a kit the map does not define, or kits need each other in a circle;
- a known crossing no longer crosses, so the list only shrinks.

References that imported targets add are not read: the content builder's targets add a build-order reference to `Builder` that the program never loads. A reference written with an MSBuild property is refused, so every reference stays checkable.

A new project gets its place in `Layers.json` in the pull request that adds it. When the check fails, move the code down, let the two sides talk through an event, component, tag or fact, or, for a crossing a later step removes, list it under `known` with its reason.

### Known crossings

Listed in `Layers.json` with their reasons, each removed by the step that moves its code:

| From | To | Removed by |
|---|---|---|
| `Creations` (door parts) | `Interaction` | Step 4 (#414): door parts move to Objects |
| `Debug` (the Interaction window) | `Interaction` | Step 4 (#414): the window moves with the kit |
| `Editor.Core` | `Buildings`, `Foliage`, `Props`, `Vehicles` | Step 5 (#415): kits add their modules and tools to the editor |
| `Editor.Assets` | `Buildings`, `Foliage`, `Props`, `Vehicles` | Step 5 (#415): the creators move into their kits |
| `Interaction`'s tests | `Abilities` | Step 4 (#414): the offer-triggers-ability test moves to Protagonist |

Not checkable by reference, so named here: `Cameras` holds the trigger areas that belong to World, `Ai` holds senses (Society material) beside paths, and `Animation` holds the named locomotion style presets and prototype kinds (Society material).

## The refactor

Five steps, one pull request each, the game playable after every one:

| Step | Issue | What happens |
|---|---|---|
| 1. The line | #411 | This page, [Tree](Tree.md), `Layers.json`, the check, solution folders by layer. No file moves |
| 2. Kit mechanism | #412 | The `.fvkit` format, copies with a base, status, update and merge, generated wiring, the first slice of the editor tools API |
| 3. Pilot | #413 | The `control` core; Controls leaves Bleeders for the engine's `Kits` and returns as a copy |
| 4. Gameplay kits | #414 | Objects, Protagonist, Society and Narrative; the menu stack, pointers, trigger areas and the requirement settle in the core |
| 5. Interface and Environment | #415 | The tools API complete, the Environment kit with the building creator, the creators join their kits, the Interface kit. The known list is empty |

Until a kit exists, its material stays where it is, placed on the kit layer. New work that is kit material lands self-contained (its own project or folder, tests and JSON context; events, components, tags and facts toward the rest), so it lifts into its kit without change.
