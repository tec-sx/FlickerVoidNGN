# The Straylight Engine

The low layer of the engine. It is one object, `Straylight.Engine.EngineCore`, that owns seven services and four managers. Everything that touches the machine (files, memory, time, threads, input, the GPU and the window, sound) goes through them. Framework (entities, scenes, physics, gameplay), Kits and the game sit above it and reach the machine only through it. The Engine knows no entities, no physics and no game.

The engine book, in the project's shared files (`engine-replan/book/`), explains each part with its schematics, the choices made and why.

## Parts

| Part | Namespace | Holds | Built |
| --- | --- | --- | --- |
| Log | `Straylight.Engine.Services.Logging` | `Log`, categories with a level each, `LogText` for messages built on the stack, console, file and memory outputs, a logger factory for libraries | yes |
| Configuration | `.Services.Configuration` | `ConfigurationManager`, one `ConfigVariable` class of five kinds, commands, the game's and the player's settings as JSON text | yes |
| Time | `.Services.Time` | `TimeManager` (a real or a manual clock, read once a frame), `FrameTimes` | yes |
| Memory | `.Services.Memory` | `MemoryManager`: the frame arena, native buffers counted by tag, pools, and the garbage collector (`CollectNow`, `HoldCollector`) | yes |
| Math | `.Services.SLMath` | `Bounds`, `Frustum` (with `CullSpheres` over one array per field), `Ray`, `DualQuaternion`, `SeededRandom` | yes; curves, rails and polygons come with their first user |
| Common | `.Services.Common` | `Handle` (four bytes: a 24-bit row and an 8-bit generation), `HandleMap`, `HandleTable<T>`, `SlotAllocator` | yes; the ring buffer comes with its first user |
| Resources | `.Services.Resources` | `ResourceManager` over `IFileSource`s (`FolderSource`, `MemoryFileSource`), kinds of files declared by their owners, `JsonFiles` | yes; the builder's source paths and schemas come with the content tools |
| Threads | `Straylight.Engine.Managers.Threads` | `ThreadManager`: worker threads running range jobs, which are structs | yes; background jobs come with streaming |
| Input | `.Managers.Input` | `InputManager`, its event buffer (`InputEvents`) the window writes into, keys, mouse buttons and up to four gamepads | yes |
| Graphics | `.Managers.Graphics` | `GraphicsManager`: the window, the Vulkan device, the swapchain, GPU objects and command lists, the shader library, the tables of textures, materials and meshes, the render scene, renderers of 20 passes, DLSS, the `r.` variables and the frame profile | yes |
| Sound | `.Managers.Sound` | `SoundManager`: 64 voices, six buses, a reverb and a limiter mixed on the sound thread, clips in native memory (wav, ogg), the device, 3D direction | yes; streamed and stretched sounds come with music in Framework |
| `EngineCore` | `Straylight.Engine` | creates the parts in order and runs `BeginFrame` and `EndFrame` | yes |

The namespace of the math library is `SLMath` because a namespace named `Math` hides `System.Math`.

## Layout

- `Source/Engine/Services/Straylight.Engine.Services.csproj`: the seven services, which reference nothing but .NET.
- `Source/Engine/Managers/<Threads|Input|Graphics|Sound>/Straylight.Engine.Managers.<Name>.csproj`: the managers, each referencing the services; Graphics also references Input, for its event buffer. No manager references another otherwise. Graphics holds the engine's shaders (`Content`, HLSL built by the content build into `Engine/Rendering`) and loads the DLSS library (`Source/Native/Dlss`) when it was built.
- `Source/Engine/Core/Straylight.Engine.csproj`: `EngineCore` and its options. The `Core` folder adds no namespace.
- Tests mirror the sources under `Tests/Engine/`, named `<Assembly>.Tests`, and see the assembly's internals.

## Rules

- **One engine object, no static state.** `EngineCore` creates and owns every part, in the order Log, Memory, Time, Configuration, Resources, Threads, Input, Graphics, Sound, and disposes them in reverse. A part is handed what it uses in its constructor and calls it through a field. A method that reads no state is static; state never is.
- **Concrete parts.** Every class is sealed and every part is a concrete class, so calls between parts can be inlined. The interfaces are where behaviour varies while the program runs: `ILogOutput`, `IFileSource`, `IResourceLoader<T>`, `IRenderPass`, `ISoundSource`, and `IJob`/`IRangeJob` as constraints on job structs.
- **News goes up as a list or, when rare, as an event.** The Engine raises three events (a variable changed, a file changed, the window resized), all on the main thread. Whatever can happen in any frame is a list its owner fills and the reader walks at a known moment (input events, finished voices, completed jobs).
- **Owners declare.** A part declares its own console variables to the Configuration Manager, its own kinds of files to the Resource Manager and its own log category. A service never lists what the parts above it have.
- **Objects for the few, tables for the many.** What exists a few times (the device, the window, a pass) is an object. What a frame handles in hundreds or thousands (meshes, lights, voices, input events) is a table inside its manager, one array per field, reached by a row or a `Handle`.
- **A frame allocates nothing.** Messages are built on the stack (`LogText`), large data lives in native memory (`MemoryManager.Allocate`, `ResourceManager.ReadNative`), per-frame scratch comes from the frame arena, and the collector is held off during play (`HoldCollector`, 256 MB by default) and run only where a pause cannot be seen (`CollectNow`).
- **Fixed when built.** The graphics API (Vulkan), development features and the processor's instruction set are decided by the build, not checked while running.
- **Public means a contract.** Nothing public names a library type (Silk.NET, Vulkan, SDL); the only outside types shown are .NET's own.
- **Failing.** Creating a part throws and names it. During a frame, expected problems come back as values (`TryLoad` and its problem text).

## Build settings

`Source/Engine/Directory.Build.props` and `Source/Engine/.editorconfig` apply to every Engine project on top of the repository's own: no implicit usings (every namespace a file uses is at its top, `System.Linq` never by default), unsafe code allowed, AOT compatible, locals not cleared (`SkipLocalsInit`, through the linked `EngineModule.cs`), and the speed analyzers (static members, sealed classes, concrete local types, span-based string calls) as errors. `BannedSymbols.txt` bans `System.Linq`, `ConcurrentBag`, `GC.Collect`, holding the collector outside the Memory Manager, `Enum.ToString` and `GetType`.

## EngineCore

```csharp
EngineOptions options = new EngineOptions();
options.Log.Outputs = new ILogOutput[] { new ConsoleLogOutput() };
options.Resources.Sources = new IFileSource[] { new FolderSource(contentFolder) };
options.SettingsFile = "Settings.fvsettings";
options.Input = true;
options.Graphics = new GraphicsOptions();
options.Graphics.Window = new WindowOptions();
options.Graphics.Window.Title = "Bleeders";
options.Sound = new SoundOptions();
options.Sound.OpenDevice = true;

EngineCore engine = EngineCore.Create(options);
while (engine.BeginFrame())
{
    // Framework's frame: its steps and systems, then engine.Graphics.BeginFrame, drawing, engine.Graphics.EndFrame.
    engine.EndFrame();
}

engine.Dispose();
```

`EngineCore.Create` makes the parts in the order Log, Memory, Time, Configuration, Resources, Threads, Input, Graphics, Sound; the game's settings file and then the player's (`UserSettingsFile`, both paths for the Resource Manager) are applied right after Resources, so every variable a manager declares starts at its saved value, and the window opens in the mode and at the size `window.Mode` and `window.Size` give. `Input`, `Graphics` and `Sound` are null unless asked for; `Workers` is all cores but two unless set, and 0 runs every job on the caller. If a part fails, the parts made before it are taken down and the exception goes on to the caller. `Dispose` takes them down in reverse.

`BeginFrame` reads the clock, pumps the window's events into Input's buffer, lets Input apply them and delivers the files that changed; it returns false, with no frame to run, once `RequestExit` was called or the window is closing. `EndFrame` lets Sound take the voices that ended into `Finished`, lets Input forget the frame's presses, empties the frame arena and closes the clock's frame. Neither allocates. The loop is the program's own; drawing is Framework's, through `engine.Graphics`.

`Samples/InputBoard` (`Straylight.Samples.InputBoard`) is a program on the engine alone: a window whose board lights up with what the keyboard, the mouse and a gamepad do, drawn as cleared rectangles, with the frame's time as a bar. Escape quits, F11 switches between windowed and borderless, F10 turns v-sync on and off; `--frames N` and `--validation` are for CI.

## Services

### Log

`new Log(options)` makes the log with its outputs; `log.Category("Sound")` gives a part its `LogCategory`, whose level is one comparison in the caller (`IsOn`). A message is a span of characters, built with `LogText` over a `stackalloc` buffer, so writing allocates nothing. Levels set before a category exists wait for it. `FileLogOutput` is the one file the engine writes without the Resource Manager, as the log starts first. `MemoryLogOutput` keeps the last lines, one array per field, for the console window, which redraws when its `Version` goes up. `log.AsFactory()` gives libraries that want an `ILoggerFactory` one over the same categories.

### Configuration

A `ConfigVariable` is a boolean, an integer, a number, a text or a choice of an enum's values (read as the value's number, set by name). Its owner keeps it in a field and copies its value into a field of its own on `Changed`, so a frame never looks a setting up by name. The `ConfigurationManager` holds the variables and commands by name (`help` is built in), runs console lines, and reads and writes settings as JSON text: `Apply` lays the game's settings on the defaults, `ApplyPlayer` the player's over them, values for variables not declared yet wait for them, and `WritePlayer` writes only what differs from the game's values (null when nothing does). Files are read and written by whoever owns them, through the Resource Manager.

### Time

`TimeManager` reads the clock once in `BeginFrame`: `Elapsed`, `ElapsedSeconds`, `Total` and `FrameCount` are fields for the rest of the frame. A frame longer than 500 ms counts as 500 ms (`WasClamped`), so a breakpoint does not throw the game forward. A manual clock moves only by `Advance`, for tests. `FrameTimes` keeps where the frames' time goes, each part averaged over about the last second, for the debug page.

### Memory

The frame arena hands out 16-byte aligned native memory that lasts until `EndFrame`; a frame that needed more makes it grow to 1.25 times the peak between frames, and the growth is logged. `Allocate` (cleared) and `AllocateUncleared` give `NativeBuffer<T>`s counted by tag (`MemoryTagType`, a fixed list of eight), `Free` takes them back, and disposing the manager logs any not given back. `Pool<T>` keeps objects to take and give back instead of making them anew, one thread to a pool. `HoldCollector` collects once and then holds the collector off within the play budget; `IsBudgetLow` turns true at three quarters, and when the budget runs out the manager logs a warning and the collector runs as usual until it is held again.

### Math

Readonly structs over `System.Numerics`. `Frustum.CullSpheres` tests many spheres at once from one array per field, eight at a time where the processor has AVX2. `SeededRandom` (SplitMix64 with Lemire's range reduction) rolls the same numbers from the same seed on every machine, so saved seeds keep their results.

### Common

`Handle` names a row of a manager's table: a 24-bit row and an 8-bit generation, zero for none, so a stale handle is caught. `HandleMap` gives handles out for rows a manager keeps in its own arrays: new rows go at the end, a removal says which row moves into the gap so the manager moves its fields the same way, and a row number is reused only after 1024 others were freed. `HandleTable<T>` does the same for whole structs, and `SlotAllocator` numbers slots, such as the bindless descriptor indices.

### Resources

The `ResourceManager` reads every file through one set of relative paths (forward slashes, never leading outside) over its sources; a later source wins over an earlier one, and `Mount` adds one on top. A file's owner declares its kind once with its extensions (`ResourceType.Json` through source-generated JSON information, or `ResourceType.Binary` with its own `IResourceLoader<T>`); `Load<T>` reads a file the first time and returns the same object after, on any thread, and `TryLoad` gives a missing, broken or wrong file's problem as text. A kind is found by every suffix from the first dot, so `Walk.fvclip.bin` tries `.fvclip.bin`, then `.bin`. `ReadNative` reads a whole file into native memory for sounds, textures and large data.

`Write`, `WriteText` and `Save<T>` (through the kind's loader) write into the last writable source; `Delete` and `Move` work on files and whole folders. Every change, from a write here, a `NotifyChanged` or a file saved on disk, waits for the start of the next frame: `DeliverChanges` drops the kept objects of the changed files and raises `Changed` once for each, on the main thread. A watching `FolderSource` reports files other programs saved once their writes have settled (100 ms) and they can be read, retries a file another program holds after 500 ms, and does not report its own writes back. `MemoryFileSource` holds files for tests and tools.

`JsonFiles` is the one way the engine reads and writes JSON: comments and trailing commas allowed, a broken file named at the front of the message, writing indented, and `Merge` and `Diff` for settings laid over each other.

## Managers

### Threads

`new ThreadManager(workers, log)` starts the worker threads; `ThreadManager.DefaultWorkerCount(cores)` leaves two cores for the main and sound threads, and 0 workers runs every job on the caller, as tests want. A job is a struct that meets `IRangeJob`: `For(ref job, count, batch)` splits 0 to `count` into ranges of `batch`, the workers and the caller take ranges from one counter, and the call returns when all are done, with the job as the ranges left it. The manager calls the struct's own `Execute` through a function pointer to a generic runner made for that struct, so no call goes through the interface and running a job allocates nothing. Each range must touch only its own indices. A failure in a range is thrown on the caller once every range has run. A `For` called inside a job, or from a second thread while one runs, runs on its own thread. `IsMainThread` tells the thread that made the manager, and `AssertMainThread` checks it in development builds only.

### Input

The window writes what the devices did into `input.Events` as 12-byte `InputEvent`s (`InputEvent.KeyDown(Key.Space)`, `MouseMoved`, `GamepadAxisMoved` and so on; a gamepad's name comes with `Events.ConnectGamepad`), and a test or a recording writes its own the same way. `BeginFrame` applies them in order and `EndFrame` forgets the frame's presses, releases, movement, scrolling and typed text. Every question after (`IsDown`, `WasPressed`, `WasReleased` for keys, mouse buttons and gamepad buttons, `MousePosition`, `MouseDelta`, `ScrollDelta`, `TypedText`, `GetAxis`) reads bits and numbers held in the manager. A key held down repeats, but only its first down is a press; a press and a release in one frame count as both. Losing focus releases everything held, and a gamepad that goes away lets go of its buttons and sticks. `Key` numbers are SDL's scancodes, all below 256, so the window turns one into the other with a cast and the keys held are four 64-bit words; mouse and gamepad buttons carry SDL's numbers too, and gamepad buttons are named by place (`South`, `East`, `West`, `North`). Sticks read 0 inside `GamepadDeadZone` (0.15), and what is past it is spread over the whole range. Actions, maps, contexts, bindings and the names keys are shown by are Framework's, over this.

### Graphics

`new GraphicsManager(options, configuration, input.Events, log)` opens the window (none when `options.Window` is null, to draw off screen), the device and the window's swapchain, and declares the `window.Mode` and `window.Size` variables. Each frame, `BeginFrame(out target)` hands out the frame's command list, begun, and the back buffer to draw into (null off screen), and `EndFrame` moves the back buffer to presenting, submits and presents. While the window is minimized `BeginFrame` returns null and the frame draws nothing. A resize waits for the next `BeginFrame`, which makes the swapchain anew at the window's size in pixels; `Resized` tells the parts above.

**Window.** A window on SDL2 itself, with no layer between: `PumpEvents` reads SDL's events once a frame with `SDL_PollEvent` and writes keys, typed text, the mouse and gamepads straight into Input's buffer as `InputEvent`s, so no callback and no delegate runs per event. Key repeats are dropped there, text arrives one character at a time from UTF-8 decoded on the stack, and gamepads are opened as they arrive, by slot. The window's own events change its fields (`Size`, `IsMinimized`, `IsClosing`, `DisplaySizes`) and lose focus into Input. `Handles` gives the native window (Win32, X11 or Wayland) for the swapchain and nothing else. `WindowSettings` copies `window.Mode` (windowed, borderless, full screen) and `window.Size` (`1920x1080`) into fields and applies them to the window when they change; a size that does not parse keeps the last one.

**Device.** One Vulkan 1.3 device with one graphics queue, dynamic rendering and synchronization 2, opened with validation when asked. Its features are bits fixed when it opens: `RayQueries` (acceleration structures and ray queries, when asked for and present) and `Timestamps`. A timeline semaphore counts submissions: `Submit` signals the next value, and the GPU's progress is one read of the semaphore, without fences.

**Bindless.** Every buffer, texture, sampler and scene acceleration structure gets a `BindlessIndex` when it is made, written once into five descriptor tables every pipeline shares: read textures, buffers and writable textures in one range of 65,536 indices, 256 samplers and, with ray queries, 256 scenes. One pipeline layout covers them, and its only other input is 128 bytes of push constants; the tables are bound once when a command list begins. A draw binds no descriptors: a shader reads what it uses by the indices pushed with `PushConstants`. Index 0, which means none, holds a placeholder of each kind, so a shader given no object reads something harmless.

**GPU objects.** `GpuBuffer`, `GpuTexture`, `GpuSampler`, `GpuPipeline` and `GpuAccelerationStructure` are sealed classes made by the device from description structs (`BufferDescription`, `TextureDescription` and so on). Buffers live in GPU, upload or readback memory; uploads and readbacks are mapped once and stay mapped. Disposing one frees nothing at once: its handles and slots go into a ring of pending releases, plain structs with the submission value they wait for, and `Submit` and `WaitIdle` destroy those the GPU has passed. No closure or delegate is made for a release. The device counts its memory (`GetInfo`: allocated bytes and allocations) and reports anything left at its own disposal through validation.

**Command lists.** `CommandList` records barriers by `ResourceState` (each state's Vulkan stage, access and layout come from one table), copies, rendering into color and depth targets, clearing rectangles of them (`ClearColor`, `ClearDepth`), pipelines, index buffers, push constants, draws, dispatches and acceleration structure builds. Bottom-level builds go out in one batch, with their scratch memory from the list's own buffer and their descriptions in arrays the list keeps, so a frame of builds allocates nothing. GPU timers (`BeginTimer`, `EndTimer`, nested, 128 a list) are read back when the list begins again, as `Timings`. `CommandListRing` gives each frame in flight its own list, so beginning a frame waits only for the frame that used that list last.

**Swapchain.** Back buffers in `Bgra8UNormSrgb`, as shaders write linear light. With `VSync` it presents in FIFO; without, in mailbox or immediate where the surface has them. The submission after an acquire waits for it on the GPU, so drawing into a back buffer starts only once the display has let go of it.

**Shaders.** `ShaderLibrary` reads the compiled entry points of one folder (`Name.EntryPoint.spv`, written by the content build) through the Resource Manager; the engine's own are in `ShaderLibrary.EngineFolder` (`Engine/Rendering`). The renderer never compiles a shader.

**The tables.** What is on the GPU lives in three tables the manager owns, each row reached by a four-byte handle (a row and its generation, zero for none), each field in an array of its own, and names used only for loading. `TextureTable` loads the DDS the content build made of a source image (`Paper.png` gives `Paper.dds`). `MaterialTable` flattens a `.fvmat` with its parents and its master (`.fvmaster`, `.fvparams`) into one GPU buffer of 32-bit values (`MaterialLayout`), whose bindless index a draw carries, and numbers masters as they are first used, so a pass keeps one pipeline per master in an array. `MeshTable` reads a baked `.fvmodel`: positions in one buffer (12 bytes a vertex, all that depth, shadows and rays read), normals and texture coordinates in another (20 bytes), one index buffer, the parts as runs of the indices, levels of detail from the `_LODn` node names, skins, and a ball and a box round the mesh and each part; `Add` and `Update` hand over a mesh made in code. `Load` throws on a missing or broken file and `TryLoad` gives its problem as text. When the content build writes a file anew, the table loads it again into the same row, so every handle sees the change; a material whose parent, master or texture changed is packed again.

**The render scene.** `RenderScene` is the frame's data, with no entities and no names, filled each frame by Framework and read by the renderer without a copy. What comes in thousands is a table, one array per field: `Meshes` (id, bounds as four float arrays, world, mesh, materials, flags, outline colour, pose), `PointLights`, `SpotLights`, `InstanceBatches` (copies kept in their owner's arrays, sent again when a row's `Version` moves on), `FogVolumes`, `ProbeVolumes`, `Indoors` and the `Skins` palette (dual-quaternion joints, a scale per joint, morph weights). What comes in ones is a field: the cameras, the focus, the sky, `Cutaway` and `Cuts` (a cut in the shot starts the frame history afresh). A frame that holds no more than the last allocates nothing.

**The renderer.** `graphics.CreateRenderer(format)` gives one renderer per view (the game, each editor viewport, a preview), and `Render(commands, scene, target)` draws the scene from its first camera, or from the camera given. It reads the `LightingMood` it holds (sun and moon, ambient, sky colours, fog and haze, beams, weather, the canvas, the grade, the lens flare) and its own switches (`LocalLights`, `GpuLightClusters`, `Probes`, `LiveProbes`, `RayTracing`, `Upscaling`, `RayReconstruction`, `DepthFades`, `MaxSkinWeights`, `DebugView`, `Sky`, `FlatLook`). Each frame it first works on the CPU: it culls the meshes against the view eight spheres at a time, culls instance batches, gathers the lights and hands out shadow tiles, finds the probes, culls the shadow casters and what rays see, picks each mesh's level of detail by its size on screen, lists one draw per part (`DrawList`, one array per field), and writes the frame's data (view, sun, lights, clusters, draws, the targets' indices) into one upload buffer per frame in flight. Then it records its 20 passes, each a field of its own sealed type, in a fixed order: skinning, ray tracing structures, probes, light culling, instancing, shadows, geometry (depth and a G-buffer of albedo, normal, material, object depth and motion), screen shadows (only without rays), shadow rays, fog, lighting (into a 16-bit float target), sky, glass, weather, beams, depth fade, upscaling, post-processing (bloom, the lens flare, the grade over the canvas), the debug view and outlines. Passes added from above (`AddPass`, an `IRenderPass`) are recorded last. A pass's pipelines and textures exist only while it draws something; a frame like the last allocates nothing.

**Lights and shadows.** Point and spot lights are sorted into 16 by 9 by 24 clusters on the GPU (or the CPU with `GpuLightClusters` off), up to 128 lights a cluster. Every shadow is drawn into one 4096 depth atlas: the sun's 2048 quarter first, then 512 tiles for spot lights (one) and point lights (six), first come first served. A tile keeps what it drew while nothing in it moves; the sun's tile scrolls by whole texels as it follows the camera, and only the new strips are drawn.

**Ray tracing.** Where the device has ray queries and `RayTracing` is on, a bottom-level structure per mesh part (and per posed part, refitted when it moves) and a top-level structure of every caster are built each frame; the sun and three lamps are traced a ray a pixel and filtered over frames, with the ambient occlusion, and draw no shadow map unless the air needs one. The first irradiance volume's probes are traced live (128 rays a probe a frame), and `IrradianceBaker` bakes a volume's probes with 1,024 rays into the data a `.fvprobes` file holds.

**Skinning and instancing.** Posed meshes are skinned by a compute pass into buffers kept by the row's id, two sets used in turn so motion reads the frame before; a pose unchanged since the frame before is not skinned again. Rows flagged `InstancedSkin` (crowds) are posed by the vertex shader instead, one draw for every copy of a part and material. Instance batches are culled copy by copy on the GPU, which writes the indirect draws.

**Upscaling.** With `Upscaling` at `Quality` or `Dlaa` and the DLSS library present, frames are drawn jittered (Halton 2, 3) at the size DLSS gives for the mode (about two thirds of the output's width and height for Quality, the output's own for DLAA), with textures sharpened by the mip bias, and DLSS fills the output; with `RayReconstruction` and traced rays, DLSS Ray Reconstruction denoises the frame's raw rays from guides the upscale pass draws. The device asks for DLSS's Vulkan extensions before it opens.

**Settings.** `graphics.Settings` (`GraphicsSettings`) holds the `r.` variables: `r.LocalLights`, `r.GpuLightClusters`, `r.Probes`, `r.RayTracing`, `r.LiveProbes`, `r.Upscaling`, `r.ViewportUpscaling`, `r.RayReconstruction`, `r.DepthFades`, `r.SkinWeights`, `r.VSync` and `r.DebugView` (not saved). `Apply(renderer)` copies them into a game renderer's fields and `ApplyToViewport(renderer)` into an editor viewport's, with its own upscaling; the program calls them on `Changed`. The manager follows `r.VSync` on its swapchain itself.

**The frame profile.** With `Profiling` on, a renderer times each step into `Profile` (`RenderProfile`): the CPU between steps with the processor's timestamp, and each pass inside a GPU timer, all under one `Renderer` timer, read back when the command list comes round again. Rows are one array per field (`Names`, `Depths`, `CpuMilliseconds`, `GpuMilliseconds`), averaged over `Window` frames (60) and published when the window is over, each followed by the timers nested in it; `FrameCpuMilliseconds` and `FrameGpuMilliseconds` are the whole frame's. Profiling allocates nothing.

**Statistics.** `Statistics` counts what the last frame drew and culled: meshes, those in view and drawn, posed and skinned meshes, instanced skins, shadow draws, shadow tiles drawn, scrolled and kept, batches drawn and culled, copies submitted and drawn, and the sizes it drew at and showed at.

### Sound

`new SoundManager(options, resources, configuration, memory, log)` declares the `.wav` and `.ogg` files to the Resource Manager and the `audio.` variables to the Configuration Manager, and with `OpenDevice` opens SDL's sound device in 32-bit floats, 48 kHz stereo, asking it for `BufferFrames` (512) at a time. Where no device opens it plays through SDL's silent driver, so voices still play out and end; `HasDevice` tells which. Without `OpenDevice` nothing pulls the mix, and `Render(stereo)` hands it out by hand, as tests and offline renders want.

**Voices.** `Play(clip, in VoiceDescription)` or `Play(source, in VoiceDescription)` returns a `VoiceHandle`: four bytes, the voice's slot (6 bits) and a generation, so a handle kept after its voice ended names nothing. The description gives the bus, the left and right gains, a low-pass cutoff, the pitch, the frame to start at (a voice whose frame has passed starts at its beginning, or `CatchUp` starts it where it would be by now), a fade in, looping, and whether it is a 3D voice. There are 64 voices. Their slots are kept on the main thread and freed only by `Update`, once the mixer said the voice ended, so a slot is never reused while the mixer still plays it; with all 64 taken, `Play` returns `VoiceHandle.None` and the log says so once. `SetVoice`, `SetDirection`, `Stop` (a fade, 50 ms unless told) and `StopAt` (on a frame, as the music's bars want) send commands; `IsPlaying` and `Finished` (the voices that ended before the last `Update`, played out, stopped or failed) read the main thread's own state. `Position` is the frames handed to the device so far, the clock that start frames are counted on.

**Thread model.** The mixer runs on SDL's audio thread, and the main thread reaches it through two lock-free queues of one writer and one reader each: commands go down (1,024 of 56 bytes, written in place), and the slots of voices that ended come up (64). The meters, the position and a source's failure are single values written with atomic operations; no lock is taken on either side. The mixer renders whole blocks of 256 frames (5.3 ms); a command takes hold at the start of the next block, and when the device asks for less than a block, the rest is kept and handed out first next time. The device's callback is a static `[UnmanagedCallersOnly]` method that finds the manager through a `GCHandle`, so no delegate is kept alive for it and the thread never allocates. A source that throws ends its voice; the failure is logged at the next `Update`, on the main thread.

**The voice table.** The mixer keeps its voices as a table, one array per field (bus, gains then and now, cutoff and filter state, read position and step, start and stop frames, flags), with the playing rows packed at the front and a slot to row map, so a command finds its voice in one read and a block walks only the voices that play. Rows go by swapping in the last.

**A block.** Voices are mixed into their bus's buffer: a clip at pitch 1 with steady gains goes straight from its samples into the bus, a vector at a time (mono spread to both sides); pitched clips are read with linear interpolation; sources fill a scratch block; filters and gain changes run per voice, the gains ramped across the block so changes never click. Each bus (Master, Music, Ambience, Effects, Dialogue, Interface) has a gain, a cutoff and a pause; a bus nothing was written into and whose filter and gain are still is skipped. The world's buses (Ambience, Effects and Dialogue) also feed the reverb (`SetReverb`: wet, size, damping), a Freeverb of eight combs and four all-passes per side; the music and the interface stay dry. Last comes the limiter over the whole mix: it turns the mix down at once to keep every sample under the ceiling, holds the cut 30 ms and lets it go over about 120 ms. `TakeMeters` gives the peaks of each voice and bus, the limiter's lowest gain and the device's timing (callbacks, late ones, the longest gap and render, the load) since the last take.

**Clips.** `LoadClip(path)` decodes a `.wav` (8, 16, 24 and 32-bit integers or 32-bit floats) or an `.ogg` (NVorbis) into native memory counted under `MemoryTagType.Sound`; `CreateClip` copies samples given. The mixer reads a clip's samples where they are, at any rate (a 44.1 kHz clip steps by 44.1 / 48). Disposing a clip that still plays frees its samples once its last voice ended; disposing the manager frees every clip.

**3D voices.** A 3D voice is mixed as mono. Its owner sets its direction from the listener, in the listener's axes (x right, y up, -z ahead), and its gain each frame (`SetDirection`). With Steam Audio's library present (`IsHeadRelated`, turned off with `HeadRelated = false`), a binaural effect per slot, all 64 made when the manager starts, gives it the head-related filter of its direction; without it, the voice is panned with equal power. Distance, occlusion and the listener's place are Framework's: it turns them into the direction and the gain.

**Settings.** `audio.Master`, `audio.Music`, `audio.Ambience`, `audio.Effects`, `audio.Dialogue` and `audio.Interface` (0 to 1) multiply the gain `SetBus` gives each bus; `audio.LimiterInput` (decibels, -24 to 24) is the gain the mix gets before the limiter and `audio.LimiterCeiling` (-0.1 dB) its ceiling. They take hold at the next block when they change.

**Measured cost** (a 2.1 GHz Xeon, per block of 256 frames, which lasts 5,333 µs): nothing playing 0.3 µs; 64 clips 9 to 12 µs, 17 to 20 µs with the reverb; 64 pitched clips 40 to 47 µs; 64 panned 3D voices 25 to 30 µs; 64 head-related voices about 617 µs (9.5 µs each, Steam Audio's own filter), 11.6% of one core. Steam Audio with its head-related filters takes about 19.5 MB and each binaural effect about 64 KB; without it the manager takes about 7.7 MB. The mixer's hot methods are compiled fully optimized from their first call (`AggressiveOptimization`), as the audio thread would otherwise run unoptimized code for its first seconds, and the reverb adds 10<sup>-18</sup> to its input, so a dying tail never reaches the slow subnormal floats.

Sounds streamed from disk, time stretched sounds and the music's sources (a grid of loops on bars) are `ISoundSource`s that come with the music in Framework.
