# FlickerVoidNGN

The engine for a third-person narrative RPG/adventure with an orthographic 2.5D look: 3D scenes, hand-drawn textures, a 2D feel. Lighting matters most. The game is player-paced: no decay timers or forced timings. The game itself is `tec-sx/Bleeders`.

## Levels

New code goes in four levels. Each one may use only the levels below it, which the build checks (`Source/Levels.props`).

1. **Engine** (`Source/Engine`, `Straylight.Engine.*`): the only way to the machine (files, memory, time, threads, input, GPU, window, sound), with services and managers under one `EngineCore`. Optimized to the limit. Read `Docs/Engine.md` first.
2. **Framework** (`Source/Framework`, `Straylight.Framework.*`): the kit for making kits. Entities are ids, and their data lives in tables owned by managers (Physics, Navigation, Animation, Graphics, Audio, Direction, Input, UI), with `Game` and `GameModule` at the top. It names nothing the player meets and knows no module. Read `Docs/Framework.md` first.
3. **Extensions** (`Source/Extensions/<Group>/<Name>`, `Straylight.Extensions.<Name>`): systems a game switches on by listing them in its `Config/Build.props`, grouped as Population (Character, Boids, Senses, Acts), World (Architect, Atmosphere, Terrain, Water, Foliage, Props, Vehicles), Presentation (Camera, Music) and Interface (Debug). Read `Docs/Extensions.md` first.
4. **Kits** (`Source/Kits/<Group>/<Name>`, `Straylight.Kits.<Name>`): templates copied into a game by its build and changed there, grouped as Protagonist (Interaction, Inventory, Attributes, Abilities, Driving, Handling), World (Creatures, Map) and Narrative (Dialogue, Story), beside Interface. Read `Docs/Kits.md` first.

Folders sort the projects (the Framework's are Gameplay, Presentation and Interface) and are in no name: a project is its level and its own name, `Straylight.Framework.Animation` in `Source/Framework/Gameplay/Animation`. Sort by what a reader looks for: World is what is around you, Protagonist what the player can do. Tests and the solutions' folders follow the same tree.

The editor (`Source/Editor`, `Straylight.Editor`) opens a game's `.slproject` through the game's `GameSetup`. Read `Docs/Editor.md` first.

The tools (`Source/Tools`: Builder, ShaderCompiler, Blender, ViewGenerator, which checks a project's views as it is built, Language, the language server that checks and completes a game's files in an IDE, VisualStudio, the extension around it, in no solution and built on Windows, and Project, the command `straylight` that makes a new game from `Templates/Game` and copies and compares kits) sit beside the levels: they use them as a game does, no level uses them, and the C# ones follow the same code rules.

## Stack

- .NET 10, C#. Release builds are NativeAOT for x86-64-v3 (AVX2, nothing older than 2016), so avoid reflection and use source-generated JSON.
- Vulkan 1.3 through Silk.NET, on Windows and Linux. Shaders are HLSL compiled by DXC to SPIR-V by the content build, and a `.hlsl` is compiled only through a `.slshader` beside it.
- Jolt (JoltPhysicsSharp), Recast (DotRecast), Dear ImGui (Hexa.NET.ImGui) for debug panels, Steam Audio, and DLSS (`Source/Native/Dlss`).
- File types use `sl` extensions (`.slscene`, `.slcharacter`, `.slenv`…). Text files are JSON, with comments and trailing commas allowed (`JsonFiles`), but for the interface's own markup and styles (`.slview`, `.slstyle`; `Docs/Framework.md`, Elements).
- Reuse .NET, these libraries and open source (Stride, MIT) before writing our own. List what you copy in `THIRD-PARTY-NOTICES.md`.

## Code rules

- No syntactic sugar; code must be readable by a C++ developer. Don't use `var`, lambdas, LINQ, string interpolation, switch expressions, records, primary constructors, target-typed `new`, collection expressions, tuples, `is X x` patterns, or expression bodies (except a getter that returns a field). Do use what changes the generated code: `Span`, `ref`/`in`, `readonly struct`, `stackalloc`, `sealed`, `static`, SIMD.
- Performance: a frame allocates nothing. Use tables (one array per field) for the many and objects for the few. Prefer static methods, inlining and short call chains, and avoid virtual calls in hot code. Never call a gain negligible: measure it and report the number.
- The build refuses only some of these (`var`, expression-bodied methods, the levels' banned calls); reviews hold the rest.
- Don't nest calls: store a result in a variable before passing it on. Don't chain ternaries. `using` directives go with System first.
- One main type per file, file-scoped namespaces, namespaces that follow folders. Minimal comments: a one-sentence `<summary>` on a type. Warnings are errors.
- Find the root cause and design before adding code. Prefer removing and simplifying.
- Don't create projects or folders ahead of the step that needs them.

## Tests

- Work TDD: write the tests first, as the spec. Use xUnit v3, AwesomeAssertions and NSubstitute. Each class under test is built by `<Class>TestsBuilder.cs` beside its tests.
- Tests follow the performance rules where they measure; the style rules don't bind them.
- Tests mirror the sources under `Tests/`. Graphics tests run on any GPU, including lavapipe in the cloud (set `LP_PERF=no_rast_linear`), and skip when there is none.
- Build and test with `dotnet build FlickerVoidNGN.slnx` and `dotnet test --solution FlickerVoidNGN.slnx`. Samples: `Samples/Straylight.Samples.slnx` (list every project a sample is made of, or Visual Studio stops on NU1105).
- `Samples/Courtyard` is the gate sample: a small game on every kit and every extension but Terrain, Water, Foliage and Architect, started as every game is (`--help`; `Docs/Framework.md`, `GameProgram`) and with options of its own: `--stress` (the yard grown by `--lights`, `--shadowed`, `--props`, `--crowd`, `--fog`; `Scenes/Stress.slscene` for the editor), `--carry` (a hand that takes the yard's crate, puts it down and throws it, by clicks), `--drive` (a hand that gets into the yard's car, hitches the trailer, drives and leaves it), `--night` (a keeper must miss the player in the dark and notice it under a lamp) and `--press` (keys and entities to click, in order). `--headless` is the gate, `--check` reads all the content and fails when any of it is wrong.
- `Samples/Showcase` is the world to look at: twelve levels made of scene files alone (Valley, River, Wood through its seasons, Meadow, Lake, Sea, Canal, Pool, Street, House, Tavern, and Alley, dressed with decals and painted layers) on Terrain, Water, Foliage, Vehicles, Architect, Props and Atmosphere, its keys on the debug page, which F1 hides (PageDown and PageUp change level, C the camera, the mouse turns it while a button is held, the wheel zooms, W, A, S, D, E and Q move it, Shift faster, the comma and the full stop turn the hour): `--scene Wood`, `--camera Low`, `--hour 15`, `--picture wood.png`, `--set r.AntiAliasing=Msaa4x` (Off, Cmaa2, Msaa4x, Dlaa, DlssQuality), `--profile`.

## Work

- Plan first: before any fix or feature, explain the design or plan and wait for the owner's go, unless the request says to start right away. Build nothing the owner didn't ask for; what the owner tells about their own work is context, and gaps found on the way are reported, not built.
- Branches: `feature/`, `improvement/` or `bug/` plus what the work does. Open a PR only after the owner has tested locally.
- Keep the level's doc (`Docs/<Level>.md`, `Editor.md`) in step with the code in the same commit.
- Effort follows the step: medium for mechanical work, high for design and engine logic, max only for the hardest.
