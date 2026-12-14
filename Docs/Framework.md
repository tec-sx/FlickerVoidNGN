# The Straylight Framework

The layer above the Straylight Engine (`Docs/Engine.md`) and below the kits and the game: the kit for making kits. It holds what every game is made of and names nothing the player meets: entities and their tables, scenes, rules, flow, state trees, saves and texts in its root, and one manager each for physics, navigation, animation, graphics, audio, direction, input and the interface. A kit (doors, residents, a menu system) is built from its parts; the game picks its kits.

The plan, its schematics and its classes are in the project's shared files (`engine-replan/framework/plan/`); the Framework book (`engine-replan/framework/book/`) explains each part as it is built, with its schematics, its choices and its measurements.

## Parts

| Part | Namespace | Holds | Built |
| --- | --- | --- | --- |
| Entities | `Straylight.Framework.Entities` | `Entity` (four bytes: a 24-bit index and an 8-bit generation), `EntityManager`, `EntityMap`, `ComponentTable<T>`, `ComponentKind`, `ComponentKind<T>`, `ComponentKinds`, `TransformManager`, `Transform`, `EntityId`, `EntityNames` | yes |

The other parts arrive in the plan's order: rules, events and texts; scenes, saves, flow and behaviour with the game object and the kit contract; then physics, navigation, animation, graphics, audio, direction, input and the interface.

## Layout

- `Source/Framework/Root/Straylight.Framework.csproj`: the root, which references the Engine's services alone. The folder `Root` adds no namespace.
- Tests mirror the sources under `Tests/Framework` (`Tests/Framework/Root/Straylight.Framework.Tests.csproj`).

## Rules

- **It names nothing the player meets.** A piece that starts to name a game thing belongs to a kit.
- **An entity is an id.** It has no data and no behaviour. What it is said to have is a row in a table that some manager owns, one array per field, found by the entity's row in that table. There are no archetypes and no queries across tables: a system walks its own table and looks other tables up by entity, one array read each.
- **Uses point down; read down, lists up.** A project references only projects below it. An upper part calls a lower one when it needs a value; what happened once is a row in a list the lower part keeps. No delegate, callback or event bus runs between projects.
- **Owners declare.** A kind of component is declared once, by the part that owns its table, to `ComponentKinds`.
- **The discipline loosens upward.** Code that runs for every entity in every frame keeps the Engine's rules whole: tables, no allocation in a frame, no virtual call per row. Code that runs when something happens may favour clarity.
- **The runtime id is never written.** Files and saves name an entity by its `EntityId`.
- **Creating fails loudly, running does not.** A programming error (a second row for one entity, a transform under its own child, a row asked of an entity without one) throws; destroying a dead entity or removing a missing row does nothing.

## Build settings

`Source/Framework/Directory.Build.props` and `Source/Framework/.editorconfig` give every Framework project the Engine's settings: no implicit usings, unsafe code allowed, AOT compatible, locals not cleared (`SkipLocalsInit`, through the linked `FrameworkModule.cs`), the same analyzers as errors, and the Engine's `BannedSymbols.txt`.

## Entities

- **`Entity`**: four bytes, an index of 24 bits and a generation of 8, zero for `None`. Generations start at 1 and skip 0 when they wrap.
- **`EntityManager`** gives entities out (`Create`, or a batch with `Create(Span<Entity>)`) and takes them back. `Destroy` makes an entity dead at once (`IsAlive` is false from that call) and lists it in `Destroyed`; its rows stay in their tables until the frame's end, when every table removes the destroyed rows (`RemoveDestroyed`) and `Sweep` sends their indices to wait. A freed index is given out again only after `ReuseAfter` (1024) others were freed, so a kept entity of a past life is caught until its index came back 255 times. Entities start active; `SetActive` lists a change once in `ActiveChanged` until the sweep.
- **`EntityMap`** is the row index every table is built on: entity to row in one array read (`GetRow`, -1 for none), row to entity, rows packed. `Remove` moves the last row into the gap and says which row moved (`movedRow`, the same row when the removed one was last), so the owner copies its own arrays the same way. `Reorder` puts the rows in a new order.
- **`ComponentTable<T>`** is a ready-made table of structs over a map, for a small component not walked by thousands each frame: `ref T Add`, `ref T Get`, `TryGetRow`, `Remove`, `Rows` and `Entities` by row. Managers with hot data keep their own arrays.
- **`ComponentKind`** is what a table tells scenes and tools about itself: its `Name` (the key in scene files), its reading `Order`, and how to `Read` a scene's rows of it in one batch, `Write` one row back, `Has`, `Remove` and `RemoveDestroyed`; `Activate` and `Deactivate` when play begins or ends for its rows. **`ComponentKind<T>`** is one over a `ComponentTable<T>`, read and written through a source-generated `JsonTypeInfo<T>`, so a kit declares a simple component in one line. **`ComponentKinds`** holds every kind by name, each declared once, in reading order.
- **`TransformManager`** keeps where every entity is: local position, rotation and scale, parent, first and last child, siblings (children keep the order they were added in), the world matrix and the world rotation, one array per field by row. Setting a place (`SetLocal`, `SetWorld`, or `SetWorld` over a batch, as physics writes its bodies) or a parent makes the world matrices of that entity and of everything under it at once, walking the child and sibling links, so a world place read is always current. `UpdateWorld` runs once a frame and turns what moved since the last call into the `Moved` list, each entity once, which is what graphics writes to the renderer. Removing an entity's place leaves its children where they are in the world, as roots. `Worlds` gives the matrices by row for readers that walk many.
- **`EntityId`**: the name an entity keeps in files and saves, eight bytes written as sixteen hex digits (`Parse`, `TryParse`, `TryFormat`). `Combine` gives a part inside a placed template its id from the placement's and its own local one, the same on every run.
- **`EntityNames`** keeps an entity's three names apart: its runtime entity, its file id (`GetId`, `Find`) and the name tools and logs show (`GetName`, never identity). An id names one entity.
