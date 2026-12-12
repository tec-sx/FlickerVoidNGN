# FlickerVoidNGN

A C# engine built for fast prototyping and easy development.

The target game is a third-person narrative RPG/adventure with an orthographic 2.5D look: 3D scenes with hand-drawn textures and a 2D feel. It is neither 2D-first nor photoreal. Lighting is the most important part of the look. The game is player-paced: no decay timers or forced timings.

Plan, decisions and roadmap: `Docs/Plan.md`.

## Stack

- .NET 10 LTS; NativeAOT for release builds, so runtime libraries set `IsAotCompatible` and avoid reflection (use source generators, such as System.Text.Json source generation).
- Silk.NET for windowing, input and graphics bindings. Vulkan 1.3 only, on Windows and Linux (Direct3D 12 was dropped: Vulkan has the RTX features, and one API halves the graphics code and its tests).
- HLSL shaders, compiled by DXC to SPIR-V. The `ShaderCompiler` tool (`Source/Tools/ShaderCompiler`) wraps DXC for the builder and for tests and depends on nothing; games never compile shaders, they load the builder's `.spv` files through `ShaderLibrary`.
- Arch for entities and components, Jolt (through JoltPhysicsSharp) for physics, SharpGLTF for glTF.
- Sound through the engine's own mixer (`Source/Engine/Audio`), played by SDL2 (`Silk.NET.SDL`), with NVorbis for Ogg files; Valve's Steam Audio (`phonon`, fetched by `Source/Native/SteamAudio`, Apache 2.0) gives 3D sounds their head-related direction (`Docs/Modules/Audio.md`).
- NVIDIA's DLSS SDK through the engine's one native library, `Source/Native/Dlss` (a C API over the SDK's static library), which its `build.ps1` or `build.sh` fetches the SDK for and builds into `artifacts/native`; programs run without DLSS until it is built (`Docs/Modules/Rendering.md`). Native libraries build themselves on the first build that needs them (`Source/Native/Native.targets`: DLSS from Graphics.Vulkan, Manifold from Editor Core, meshoptimizer from the Builder (its simplifier makes levels of detail), when the file is missing and not on CI), so a fresh clone builds and runs with F5 or one `dotnet build`.
- Avalonia for the editor, with its GPU interop for the viewport: four projects in `Source/Editor` (`Shell`, the program and the only one using Avalonia; `Core`, `Assets` and `Persistence`, which run headless in tests), MVVM on CommunityToolkit.Mvvm (`Docs/Modules/Editor.md`).
- One codebase for Windows and Linux. When something is OS-specific, build it for Windows first and leave a `// TODO(Linux): ...` note on the Linux side.

## Layout

- `Source/Engine/<Module>/FlickerVoid.Engine.<Module>.csproj`, `Source/Editor/<Module>/FlickerVoid.Editor.<Module>.csproj` and `Source/Tools/<Module>/FlickerVoid.Tools.<Module>.csproj`, tests in the same folders under `Tests/` (`FlickerVoid.Engine.<Module>.Tests.csproj` and so on). Namespaces follow folders. `Source/Native/Dlss` is the one native library (C++ and CMake, outside the solutions).
- Inside a module, folders group by what code is about: Graphics and Graphics.Vulkan by resource kind (`Devices`, `Buffers`, `Textures`, `Samplers`, `Pipelines`, `Commands`, `Presentation`, `Resources`/`Descriptors`); Rendering by feature (`Cameras`, `Meshes`, `Instancing`, `Materials`, `Lighting`, `Shadows`, `GlobalIllumination`, `PostProcessing`, `Sky`, `Outlines`, `Weather`, `Extraction`, `Pipeline`); Runtime and Platform likewise (`Loop`, `Windowing`, `Native`).
- Engine file types carry `fv` extensions: scenes `.fvscene`, materials `.fvmat`, lighting moods `.fvmood`, environments `.fvenv`, lenses `.fvlens`, canvases `.fvcanvas`, lens flares `.fvflare`, texture settings `.fvtexture`, model import settings `.fvimport`, shader descriptions `.fvshader` (built shader parameters `.fvparams`), baked models `.fvmodel` and their rigs `.fvrig`, skeletons `.fvskeleton`, clips `.fvclip` (built `.fvclip.bin`), blend spaces `.fvblend`, animation setups `.fvanim`, baked probes `.fvprobes`, entity templates `.fventity`, vehicles `.fvvehicle`, buildings `.fvbuilding`, props `.fvprop`, foliage `.fvfoliage`, data assets `.fvdata`, data tables `.fvtable`, flow graphs `.fvflow`, projects `.fvproject`, settings `.fvsettings`, string tables `.fvstrings`, the project's declared tags `.fvtags`. Text ones are JSON with a `$schema`; standard formats keep theirs (`.glb`, `.png`, `.hlsl`, `.dds`, `.spv`).
- Modules arrive with their roadmap stage (`Docs/Plan.md`). Don't create empty projects, folders or classes ahead of their stage.
- Samples that show a stage's gate: `Samples/<Name>/FlickerVoid.Samples.<Name>.csproj`, in their own solution `Samples/FlickerVoid.Samples.slnx`.
- Dependencies only point down, layer by layer (`Docs/Layers.md`, checked by `Tests/Architecture` against `Layers.json`): Editor -> Rendering -> Graphics -> Runtime -> Gameplay; inside the editor, Shell -> Assets, Persistence and Core, Assets -> Core and Tools' Builder (the Compression dock imports a clip's source take), and Core -> Rendering, Animation, Cameras, Audio, Vehicles, Buildings, Props, Foliage, Characters and Ai (the building creator's Walk plays the building), while Persistence references nothing; Tools' Builder -> ShaderCompiler, Rendering and Animation (it bakes clips and rigs), and Generators references nothing of the engine (netstandard2.0, as Roslyn needs). Engine source projects never reference Tools or Editor; engine tests may (`Tests/Engine/Graphics` compiles shaders with the ShaderCompiler tool); Physics and Platform (window and input) -> Runtime; Interaction -> Platform, Physics (its traces) and Rendering (outlines and the live camera); Animation -> Rendering (it fills the renderer's skin palette), Creations (a placed character's body is a part), Cameras (shots start timelines), Flow (a flow node plays one) and Runtime; Audio -> Flow, Rendering, Cameras and Animation (the listener's ears turn with the active camera, indoor volumes dull the ambience, music areas are trigger areas, and it plays the sounds timelines ask for); Creations -> Runtime and Interaction (a door's toggle moves its joint); Vehicles -> Creations, Physics and Rendering; Buildings -> Creations, Physics, Rendering and Cameras (a building places its own shots and their triggers); Foliage -> Creations, Physics and Rendering; Props -> Creations, Physics and Rendering; `Hosting` -> Platform, Rendering, Animation, Audio and Graphics.Vulkan runs a game in a window (`SceneHost`: device, the SDL audio device when the game added audio, game with rendering and animation, the built content (also its `IContentManager` service), the `--scene`/`--mood`/`--frames`/`--saves`/`--validation`/`--debug`/`--ready` options read by `HostOptions`, and `SceneRenderSystem` drawing last with an optional `IFrameOverlay` and closing the window on Escape unless the game turns `CloseOnEscape` off; its `MoodSystem` keeps the mood drawn each frame, with `--mood` in place of the scene's `SceneMood`), which the template's launcher and the samples use. `Gameplay` holds the engine-neutral rules (definitions, fragments, tags, facts, conditions, effects, scales) and depends on no other engine module; conditions read entities through `IEntityView`, which Runtime implements over Arch (`WorldEntityView`). Game builds never contain editor code. `Debug` (Dear ImGui panels for development: engine stats and rendering switches, and `DebugWindow` for a project's own panels, as in Cog) depends on Hosting, and `DebugUi` is a frame overlay; samples and projects reference it and show it with `--debug` or F1, and release builds leave it out.
- Benchmarks of the engine's hot code paths (BenchmarkDotNet) are in `Benchmarks/FlickerVoid.Engine.Benchmarks.csproj`, one class per path, grouped by module (`Rendering/WorldExtractorBenchmarks.cs`). Run them with `dotnet run --project Benchmarks -c Release -- --filter '*'`; `--profiler EP` adds a CPU trace of each benchmark (`.speedscope.json`, opened in speedscope.app) showing where the time goes. The Benchmarks workflow runs them on every push and pull request: a results table, a comparison with main and charts (`.github/scripts/BenchmarkCharts.cs`, Mermaid: this run per benchmark, and main's history) in the run's summary, the traces as an artifact, and a commit comment when a benchmark gets 50% slower than main.

## Layers

- The engine is sorted by the ontology tree (`Docs/Tree.md`: Game -> Interface, Gameplay, Presentation -> nine nodes; the engine tree of kinds, beside each game's own tree, its tags) and split into layers (`Docs/Layers.md`, owner 2026-12-06 and 2026-12-07): the foundation (off the tree: entities, files, saves, the device, physics), the core (tree levels 1 to 3, mechanisms that know no game), kits (levels 4 and 5, one per designed system: Interface, Controls, Protagonist, Environment, Objects, Society, Narrative, Presentation; copied into a game and owned there) and the game. Tools, the editor and programs (samples, benchmarks) have their own layers.
- Decide engine or kit by the tree's depth, then by three questions (does it name something the player could name? would another kind of game want it different? will you open it while making a game?); split a mixed feature: the mechanism goes down, the name stays up. Everything that can be a tag is a tag, and a kit reads tag branches, never a game's tags.
- `Layers.json` places every project of both solutions on its layer (and kit material in its kit), and lists today's crossings as `known` with their reasons; `Tests/Architecture` fails when a project has no place, a reference points the wrong way, a kit uses a kit its kit does not need, or a known crossing is gone. A new project gets its place in the pull request that adds it; the known list only shrinks. The solution's folders follow the layers.
- Kits talk through events, components, tags and facts, or a declared one-way need; the core never names a kit. Until the kits exist (steps 2 to 5, issues #412 to #415), kit material stays where it is, and new kit material lands self-contained (its own project or folder, tests and JSON context) so it lifts out unchanged.

## Modules

Each module's behaviour, API and decisions are in `Docs/Modules`; read the one you work on first, and keep it in step with the code in the same pull request.

- `Design/EditorUi.md`: the 31 rules every editor UI follows (R1 to R31); read and follow them for any editor UI work, and check a UI pull request against them.
- `Editor.md`: the editor's projects, MVVM, viewport, outliner, inspector, undo, unsaved content, asset browser, the material, texture and flow editors, the Character Tool and the setup editor.
- `Rendering.md`: extraction, the pass pipeline, culling, skinning, instanced skins and levels of detail, the sky, outlines and outline requests, indoors, cutaways and doorways.
- `Content.md`: the builder and its importers, textures, canvases, models and shaders, hot reload, schemas and the content check.
- `Scenes.md`: greyboxes and solids, entity templates and classes, data assets and tables, scene travel, names and references, the game loop.
- `Input.md`: input maps, actions, contexts and captures.
- `Characters.md`: point and click movement, bodies, paths and perception.
- `Animation.md`: jobs, skeletons (the UE5 Mannequin's hierarchy and Mixamo's), poses, compressed clips, rigs, pose graphs, blend spaces, the animator components, procedural nodes (IK, look, feet, jiggle, impulses, warps, locomotion style), logic (bound parameters, state machines, motion maps), timelines, the frame's phases on the worker threads, its statistics, benchmarks and the crowd sample.
- `Physics.md`: the physics interface, bodies and colliders, wheeled bodies, and the move to Jolt.
- `Audio.md`: the mixer and its buses, devices, sounds, the listener, emitters and volumes, and layered music and ambience: arrangements, layers, clips, cues, fills, shots, markers, the sequencer, the grid, music areas and the stack.
- `Cameras.md`: shots, the director, layers, triggers, cues, scripting, the depth fade and cutaways.
- `Environment.md`: curves of numbers and colors over time, the mood's values, mood overrides, environment files, the world clock, and the mood director and system that build the mood on screen from layers, and lens files.
- `Localisation.md`: keyed texts, string tables, the text localizer and the language switch; every text the player sees goes through a key.
- `Interaction.md`, `Maps.md`, `Inventory.md`, `Attributes.md` (attributes and abilities), `Flow.md`, `Story.md` (quests, knowledge and dialogue), `Saves.md` and `Ui.md` (the game's interface: Noesis views, the kit's controls, stages, counters and live XAML in development).
- `Creations.md`: the parts of creations: kinds, spawning under a placed entity and patching by part id.
- `Projects.md`: users' projects, the solutions, `.fvproject` files, the editor's project picker and splash, Compile and Play, and the template.
- `Vehicles.md`: vehicle files, their parts and the wheel rules, vehicles placed in levels, their looks from Blender (the round trip), and driving.
- `Buildings.md`: building files as plans (storeys of corners, walls, rooms, pillars and openings with doors and locks; stairs, elevators with call buttons, a roof, shots with triggers), buildings placed in levels and played without looks, and the building creator's plan tools and Walk.
- `Props.md`: prop files (objects with no rules of their own, made of boxes the creator adds and the mesh tools shape), props placed in levels, and the creator's panel.
- `Foliage.md`: foliage files (a tree or a bush grown from a seed and a shape), plants placed in levels, scatters over the ground, and the creator's panel.

## Porting from Unreal

- Read the Unreal source (FVFramework, FVGameplay and the plugins) before porting, and port its behaviour and its tests. Never write an API from memory.
- C# types drop the Unreal prefixes (`EFVCompare` -> `Compare`, `UFVCondition` -> `Condition`). Unreal's instanced UObjects (fragments, conditions, effects) become plain C# classes serialized polymorphically.
- The ontology tree (Game -> Interface, Gameplay, Presentation, three children per node) and the rule of three carry over: at most 3 of anything the player sees (HUD sections, hub pages, menu entries, dialogue choices plus cancel).

## Reuse and licences

- Find the root cause, design and plan before adding code. Adding code is not always the answer; prefer removing and simplifying. No helper for every inconvenience.
- Reuse .NET, the libraries above and open-source projects before writing our own. Stride (MIT) is the main source: copy and adapt its code where it fits, keep its copyright header in copied files and list it in `THIRD-PARTY-NOTICES.md`.

## Conventions

- Idiomatic C#: file-scoped namespaces, one main type per file named after it.
- Entities are Arch-first (owner, 2026-11-20): components are plain data structs, behaviour lives in systems, one per feature. Systems add lifecycle hooks for their components to `EntityLifecycle` (`Game.Lifecycle`: attach runs in the editor and the game, for looks from data; activate only while playing; deactivate and detach in reverse), and talk through events, plain structs sent to and handled on `Game.Events` (`EventBus`, dispatched after each group of systems). No string-addressed messages except across worlds or for deferred calls.
- Data-driven, composition over inheritance, SOLID/KISS/YAGNI, open/closed.
- Interface what is worth interfacing: services and the dependencies tests substitute (`IFactDatabase`).
- Editor UI (owner, 2026-11-26): follow `Docs/Design/EditorUi.md` always: maximum working area, 1 px hairlines, warm theme colours only, frequent actions as viewport overlay buttons, categories instead of long lists, editors open in place, one way to save.
- Don't nest calls: store a call's result in a variable before passing it to another call. Only simple getters and properties may be passed inline.
- Don't chain ternaries; use `if`/`else` or a `switch`.
- Minimal comments: a one-sentence `<summary>` on a type; on a member only when its name or logic is unclear.
- Warnings are errors.
- Effort follows the step (owner, 2026-11-28): medium for clear, mechanical or well-specified steps (renames, conversions, wiring, docs, small fixes), high for design, shared controls and engine logic with edge cases, max only for the hardest (concurrency, audio timing, a failure that resists two tries); say the level when it changes.

## Build and test

- `dotnet build FlickerVoidNGN.slnx` and `dotnet test --solution FlickerVoidNGN.slnx` (Microsoft Testing Platform, xUnit v3); the same for `Samples/FlickerVoid.Samples.slnx`.
- CI runs both on Windows and Linux for every pull request (after building the DLSS library, which turns itself off on CI's GPUs), creates and runs a project from the template, then publishes the samples with NativeAOT and runs them (the window sample on SDL's dummy video driver, the textured mesh and scene viewer samples on lavapipe, under Xvfb on Linux). Its `game` job builds and tests the game (`tec-sx/Bleeders`) against the engine being tested: the game's branch of the same name when it has one, so a change spanning both is tested together, otherwise its main. Arch components must be registered with `ArrayRegistry.Add<T>()` (scene components are, through `SceneSpawner.Register`), or NativeAOT builds fail when the first entity gets them. Cloud sessions can build and test on Linux. The editor viewport (Avalonia GPU interop) needs a real GPU: lavapipe exports no semaphores, so it is tested on the owner's PC.
- Graphics tests render on whatever GPU is present and skip when none is, and ray query tests skip where it has no ray queries (recent lavapipe has them). In CI they run on lavapipe, the software Vulkan driver: on Linux from `mesa-vulkan-drivers` plus `vulkan-validationlayers`, on Windows through `jakoch/install-vulkan-sdk-action` with its lavapipe replaced by a pinned newer Mesa's (`.github/scripts/install-newer-lavapipe.sh`: the action's 25.2.5 hangs a ray traced shadow test), with `LP_PERF=no_rast_linear`, because llvmpipe's linear rasterizer reads push constants past 16 bytes as zero, and on Linux under `xvfb-run` so the swapchain tests get a window. A test program that reports no test for 10 minutes is dumped and stopped (`--hangdump`, the Test step's limit is 40 minutes), and the job prints the long running tests and the dump's stacks (`.github/scripts/report-test-hang.sh`) and keeps the dump as an artifact.
- Unit tests use xUnit v3, NSubstitute for mocking and AwesomeAssertions (the Apache-2.0 fork of FluentAssertions) for assertions; test projects named `*.Tests` get all three from `Directory.Build.props`. The class under test is created by a builder in a separate `<Class>TestsBuilder.cs` file in the same folder (`GameTestsBuilder.cs` for `GameTests.cs`).
- Work is done TDD. Tests are written first, and serve as the Design Spec for the code.

## Versions

- The engine's version is `Version` in `Source/Directory.Build.props`: `0.<roadmap stage>.<patch>`. Bump it in the pull request that completes a stage (minor) or fixes a released one (patch). When main gets a version without a tag, CI tags the commit `v<Version>` and packs the engine modules as NuGet packages (a workflow artifact).
- Projects reference the engine's projects, not its packages, so every project build compiles the current engine. Packages are for an installed engine without source.

## Git

- Branches: `feature/<title>`, `improvement/<title>` or `fix/<title>`.
- PRs open ready for review; the owner reviews and may push to the branch.
