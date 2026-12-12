# The engine tree

The tree of kinds every game made with the engine is sorted by (owner, 2026-12-06 and 2026-12-07). Levels 1 to 3 are the engine's core, levels 4 and 5 are kits ([Layers](Layers.md)). The rule of three holds at every level: at most three children per node, as at most three of anything the player sees.

## Two trees

- **The engine tree** is this page: kinds, which every game has and fills differently. It decides the layers, the projects and the code's folders.
- **The game tree** is a game's own: its places, its people, its lore and story. It is the game's tag tree (`.fvtags`) and lives only in the game.

Everything that can be a tag is a tag (owner, 2026-12-07). A string is only a display name and comes from the tag's localised text; data (a region's shape, a district's recipe, an item's weight) hangs off the tag in a data file. A kit reads tag branches the game fills (`Place`) and never names a tag below them (`Place.Urban.Downtown`).

## Levels 1 to 3: the core

```mermaid
flowchart TB
  Game --> Interface & Gameplay & Presentation
  Interface --> Menus & HUD & Input
  Gameplay --> Protagonist & World & Narrative
  Presentation --> Graphics & Audio & Direction
```

`Game` is the root, run by `Hosting`. Each of the nine nodes is a promise the engine keeps knowing no game:

| Node | The engine's promise | Today |
|---|---|---|
| **Menus** | A stack of screens: push, pop, pages, focus, Back, and the pause a screen holds | `Ui`: the view host, `PageSlider`, `XamlNavigation`, `FocusedItem`, `PanZoom`; the menu stack comes in step 4 |
| **HUD** | Layers drawn over the scene, cheap to redraw, shown and hidden as groups | `Ui`: `GameUi`, stages; `Hosting`: frame overlays |
| **Input** | Devices, actions, contexts, bindings, pointers (cursor images, show, hide, lock) | `Platform/Input`: maps, actions, contexts, listening, saved bindings; pointers come in step 4 |
| **Protagonist** | The controlled entity: input goes to whoever holds control, which passes between protagonists, each keeping its own data. How it is steered (click, first person, third person) is a kit's | Nothing yet; the `control` component comes in step 3 |
| **World** | Bodies moving through space: collision, ground, paths, named areas, travel between scenes. No idea what the place looks like | `Characters`, `Ai` (paths), `Creations` (parts), `Physics`, scene travel; trigger areas move here from `Cameras` |
| **Narrative** | The rule set: tags, facts, conditions, effects, requirements, flow graphs, and saving them | `Gameplay`, `Flow`, saves; the shared requirement (condition plus check) is ported from the Unreal version |
| **Graphics** | Rendering, light, materials, animation | `Rendering`, `Animation` |
| **Audio** | Mixer, music, ambience, sounds, 3D | `Audio` |
| **Direction** | What is shown and heard when, as a film director decides it: cameras and shots, moods and the clock, sequences, feedback (shake, zoom punch, rumble) | `Cameras`, moods, the world clock |

## Levels 4 and 5: the kinds kits add

The children below are those of the first genre, the narrative RPG. Another genre fills a node differently: in Pacman the world is a maze, ghosts and pills, which are still environment, society and objects.

### Interface

```mermaid
flowchart TB
  Menus --> Main & InGame["In game (pause)"] & Hub
  HUD --> Information & Navigation & Action
  Input --> Pointing & Actions & Prompts
```

**Pointing** is the pointer's look, what it picks and hover; **Actions** the action list and its contexts; **Prompts** the key shown beside an action, glyphs per device and rebinding. Devices are the engine's.

### World

```mermaid
flowchart LR
  World --> Environment & Society & Objects
  Environment --> Land & Structures & Flora
  Society --> People & Organisations & Culture
  Objects --> Props & Vehicles & Items
```

Place, people, things:

- **Environment** is the place itself, what cannot be taken away without changing the place: land (terrain, roads, water), structures (buildings), flora (trees, bushes).
- **Society** is who lives there: people (residents, in the roles Main, Supporting and Crowd), organisations (businesses, factions, institutions), culture (values, customs, law).
- **Objects** are discrete things put in a place, which could be moved, taken or removed and the place would still be that place: props, vehicles, items. A door is built into a structure but behaves as a thing with its own state, so doors and locks are objects.

Interactable is a trait, not a category: anything can be made interactable, an object, a person or a wall panel. Sky, weather and time of day are staged, so they are Direction's.

**Places** organise the environment: regions hold districts, which hold places, each with borders, gates, a landmark and a recipe of what is built and who lives there. The urban planner is their editor tool; it reads the game's `Place` tags and never names one.

### Narrative

```mermaid
flowchart LR
  Narrative --> Lore & Story & Quests
  Lore --> History & Knowledge & Diary
  Story --> Dialogue & Scenes & Choices
  Quests --> Objectives & Activities & Rewards
```

Past, present, future: Lore is what happened and what is known, Story what is happening, Quests what to do next.

### Protagonist

```mermaid
flowchart LR
  Protagonist --> Identity & Possessions & Abilities
```

Identity is what the protagonist is, Possessions what they have, Abilities what they can do. Their children (where stats sit, how they open and close options) are settled with the game's mechanics.

### Presentation

Kits here are light: a look (a lens, a mood set, a canvas), a music set, camera rigs. The engine's own tools for these nodes (the environment editor, the music editor, the camera timeline) stay in the editor.

## Where the game tree attaches

| Kind | Tag branch the game fills |
|---|---|
| Places | `Place.*` |
| People, organisations, culture | `Person.*`, `Faction.*` and what the game needs |
| Items, keys | `Item.*`, `Key.*` |
| Lore, story, quests | `Topic.*`, `Quest.*` |

## Terms

`Game` stays the root's name in documents and code. The roles of characters are Main, Supporting and Crowd. "Engine tree" and "game tree" name the two trees.
