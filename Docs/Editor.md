# Editor

`Source/Editor` (`Straylight.Editor`) is the old editor (`Source/EditorLegacy`) moved onto the Straylight Framework: the same window, layout, styles, XAML views, gizmo, grid, icons and keys, with only its bindings to the game rewritten. The kits' editor UI builds on it. The old editor's panels come back in steps (below); `Source/EditorLegacy` stays as the reference for them.

## Projects

- A project is a `.slproject` JSON file: `name`, `game` (the game's C# project), `content` (its source content folder, `Content` by default), `startScene` and `splash`. Paths are relative to the file. `EditorProject` reads it; `SourceContent` is where scenes are saved, `ContentFolder` the built content beside the game.
- Opening a project builds the game (`DotnetProjectBuilder`, `-p:UseAppHost=false`, needs `FLICKERVOID_ENGINE`), then `GameCode` loads the built assembly apart (a collectible `GameLoadContext`, native libraries of its packages loaded first) and finds its `GameSetup`. Each game the editor starts gets a new setup from it. The compile button builds again and replaces the code (`GameCompiler`); edits stay.
- The project picker and the recent list are the old editor's.

## Scenes

- `SceneDocument` holds a scene file whole as JSON, so components the editor knows nothing of stay as they are; `SceneEntity` is one entry (id, name, parent, components). `EditorScene` is the old editor's edited scene over it: add, duplicate (with what hangs under it, free names, new ids), delete, rename, nest (a loop refused, the world place kept), folders, templates, hide, components and places. Every edit is a step of the old `UndoHistory` (`EntryStep` for one entry, `EntitiesStep` for an add or a delete); a drag is one group.
- The game shows the scene through `EditorView`: the game made with no window, sound or input, drawn through an off-screen view of its own from the editor's camera, the main view disabled. The edited scene is laid last as a memory file, so an edit shows before it is saved; a drag moves the entity in the game at once (`ShowLive`). The view takes the game's renderer settings and Direction's mood; the View card's switches (sky, local lights, probes, live probes, ray tracing, depth fades) change only this view.
- Avalonia runs on Vulkan (`Program.cs`), as the old editor did. Where the device can share (`GraphicsDevice.CanShare`) and Avalonia can import Vulkan images and semaphores, each frame is copied on the GPU into the view's `SharedTexture`, which the viewport imports once per size and hands to Avalonia's compositor with its two semaphores; the CPU never waits for the GPU. Elsewhere (lavapipe exports no such semaphores), or after Avalonia fails an update, the picture is read back (host-cached memory) straight into the viewport's bitmap.

## Viewport

- The old gizmo, grid, icons and overlay passes, on the Engine's `GraphicsDevice` and `ResourceManager`; their shaders and icons build to `Content/Editor`. The gizmo keeps its plane handles; W, E, R, Q and the overlay buttons choose the mode.
- Camera: Alt and the left button orbit, Alt and the middle pan, Alt and the right or the wheel zoom; F frames.
- A click picks the nearest of the physics hit and the mesh boxes the ray meets, else the entity whose place is seen nearest within 24 pixels, such as a light (`EditorView.Pick`); icons are hit first.
- Play (the top bar's button, Ctrl+P): the game plays from the scene as shown, by the real clock, through its own main view at the viewport's size, with the viewport's input; Stop (the button or Shift+Escape) makes the game anew from the scene, so nothing the play changed stays. Edits are not shown while playing. While playing, the game holds the mouse and keys (Tab and the window's shortcuts too, by a tunnel handler on the window); Shift+F1 frees them and a click in the viewport gives them back, as in Unreal. The Play pill's dots choose In editor or Standalone: Standalone starts the built game (`dotnet <game>.dll --window --sound --scene <scene>`) in its own window on the saved scene.

## Day dock

- The strip's Day tab (or a double-click on a `.slenv`) opens the old Day dock under the viewport on the environment the scene's `sceneEnvironment` names: the values of the world's light under Sun, Sky, Fog, Weather and Grade, shown at the cursor's hour over the mood's defaults; editing one writes a key at the quarter hour; the eye shows its curve or colour strip; the clock plays the day on.
- `EnvironmentCurves` reads and writes the extension's `.slenv` format (`values`, keys with `time`, `value`, `ease`, `in`, `out`) with the old editor's curves (`Core/Curves`). Edits are held unsaved in the content (`EnvironmentDocument`, one undo step each) and reach the game at once (`EditorScene.ShowFile`, laid in the view's memory source, kept through a restart). The hour goes to the world clock (`EditorScene.SetHour`); an environment other than the scene's is shown in its place without changing the file (`EnvironmentOverride`).

## Material editor

- The project menu's Materials (or a double-click on a `.slmat`) opens the old material editor in a document tab: the tree of masters and materials, each under the one it is an instance of; the parent and a row per parameter (the scene shader's from the built `Engine/Rendering/Scene.slparams`, then the master's), greyed while kept from a parent; New and New instance.
- Files are read as the engine reads them (`MaterialFiles` over the Engine's `MaterialJson`) through `MaterialLibrary`: the project's content, unsaved edits included, then the game's built content. The engine's masters and materials (`Engine/...`) are only read: picking one offers New instance. Edits are held unsaved (`MaterialDocument`, one undo step each) and reach the game at once, as environments do.
- The preview (`MaterialPreview`) is drawn by the edited game's own renderer: a scene of the editor's (sphere, cube, plane and two lamps, models from `PreviewMeshes`) loaded apart on the last layer and drawn by a view of its own for one still frame (`EditorView.RenderApart`), read back; Day, Night and Indoors set the view's mood and the engine's reflection panoramas. Drag turns the shape, right-drag the light. Nothing is drawn while the game plays.

## Flow editor

- A double-click on a `.slflow` opens the old graph editor in the file's document tab: the canvas (pan, zoom, minimap, F to frame), nodes coloured by what they do (`FlowNodeLook`), wires dragged from pin to pin, Shift+A or a wire dropped on empty space for the Add menu (the root's kinds under Flow, the game's and its extensions' under Game, from `FlowNodeTypes`); the side column shows the selected node's values and the list of every node.
- The file is edited as JSON in place (`FlowDocument`, `FlowGraphViewModel`), so a node keeps every value the game reads, and its fields are the inspector's JSON fields (`JsonFieldValue` over `FlowNodeRoot`), nested objects included, and a list of objects such as a node's effects or conditions is a field per item named by its `type` (`JsonListFieldViewModel`: add copies the last item, remove takes one out). A node's place is kept as its `x` and `y`, which the game ignores; a file written by hand is laid out left to right until a node is moved. A link names its output only when the kind has more than one (`branch`: `true`, `false`). Edits are held unsaved, one undo step each, and reach the game at once.

## Model import

- Importing or reimporting a glTF model opens the old import popup over the viewport (board 14): one model at a time with its mesh, normals, size, levels of detail, skeleton (its own rig or a skeleton file, by joints matched) and takes kept as clips, then Import (or Reimport) or Cancel, which puts every file back. The popup reads the model's facts from the glTF itself (`ModelFacts`) and writes its `.slimport` (the Builder's `ModelImportSettings`); kept takes become `.slclip` files.
- The preview (`ModelPreview`) is the built model in a scene of the editor's loaded apart, drawn by the edited game's renderer (`PreviewStage`, shared with the material preview): a rigged model by an animator playing the take (real time, so it plays while the game is still), else a mesh look; its bones are painted over the picture (`PreviewPainter`).

## Character tool

- New Character (the content drawer's New) is the old popover: a Biped, Quadruped or Volant prototype from the Character extension's skeletons, written as a model, its `.slcharacter`, idle, walk and run clips and a `Move` blend space.
- Opening a character, a clip or a blend space enters the old character tool: the level is set aside (`EditorScene.ShowAlone`) and `CharacterStage` shows the character alone in `Editor/Character/Stage.slscene` with the level's environment and the old editor's work light at the camera; Leave (or Escape) puts the level back. The stage drives the character's animator: `Play` (a `model.glb#Take`, a `.slclip` or a `.slblend`), `Hold` (a scrubbed time), `SetPhase`, `SetParameter`, and a twin beside it for the compression compare (the compressed clip written as `.slclip.bin` through `ShowFile`).
- The old Character, Preset, Clip and Blend space tabs, the Parts outliner, the clip and phase docks, the blend space graph, bones and joint labels on the viewport, the compare bar with its heat, and Open in Blender (the round trip script beside the editor) work as before; edits go through the character's own undo history.
- A view's problem (a scene the loader refuses) shows as a warning.

## Setup editor

- Opening a setup (`.slanim`) gives the old setup editor as a document tab: States (each machine's states, groups, transitions and their conditions), Pose graph (nodes by category from the game's kinds, wires, the watched pose card), Timelines (lanes, clips, events, bindings, stance) and Motion map, with the old side panel and its Parameters, Tags, Nodes and Timelines dock. Picking a setup in the character tool's explorer shows the same editor beside the character, which plays it (`CharacterStage.PlaySetup`).
- A setup is read by the Framework's own readers (`SetupTypes`: anything the game could not read makes the file unreadable) and written back by `SetupWriter`: each public field by its camel-case name, a field holding its default left out, a node, condition or timeline clip with its `type`, a timeline block under its name, and a rule's condition or effect exactly as it was read. Field forms come from the same fields (`SetupTypes.Options`), with the content files a path names. The canvas places (`x`, `y`) and notes (`comments`) are kept in the file for the editor; the game ignores them. A state without a place sits at the canvas origin, as in the old editor.
- Live shows the game's characters that play the setup (`AnimatorTable.GetSetupPath`), with their states, parameters (set ones held), tags and which nodes ran.
- The Timelines view previews the timeline in a copy of the level (`SceneTimelinePreview`): a game of the project's own with nothing drawn or heard, the level and the setup as edited laid over its content, the timeline played on the chosen player standing where the Character extension's stance stands it, stepped to the time asked. Going back plays it again from its start; an edit, other stand-ins, or going back once an event's effects ran make the copy again. Boxes of bound entities come from the edited level's meshes.
- Not yet: node costs, node readings beyond ran and value, and the pinned pose in live.

## Music editor

- Opening a music or ambience file (`.slmusic`) gives the old music editor as a document tab: the transport, cues, lanes of layers and shots with their clips' pictures, the side panel (Layer, Cue, Marker; Sounds and Arrangements) and the dock (Mixer, Clip, Live), which also opens under the level from the strip's Music tab while the music plays on. The viewport shows the music playing as a chip that mutes, the music areas as boxes with name chips, and, with a music area picked, Add music area, Walk the fox here and Listen from the fox.
- The editor keeps its own copy of the music file model (`Music/Files`, as the content builder keeps its formats), read and written by `MusicFiles` in the extension's format: a layer's scatter as one object, a shot's blocks as bars, enums and buses in camel case. A layer's `when` is kept as the file's JSON. The editor's own keys (a layer's `icon` and `group`, a cue's `color` and `triggers`, a shot's `triggers`) stay in the file; the game skips them. Edits are held unsaved (`MusicDocument`, one undo step each).
- `MusicPreview` is a small game of its own: the project's content and tags through its `GameSetup`, Engine sound and only the Music extension, nothing drawn. It plays the arrangement as the editor holds it (written, then read by the extension's `MusicReading`), from a bar, its conditions ignored unless the timeline runs on hours; `MusicPreviewPlayer` asks the extension's `MusicPlayer` by names (cues, layers, shots, files). The mixer reads the sound manager's meters, taken once a frame and held until asked; the limiter and bus volumes are the Engine's `SoundSettings`; mix states are the Framework's `MixStates`, from `Audio/Mix.slmix` (`MixSet`, whose defaults are the Framework's `Mix.Indoors` and `Mix.Paused`). The content drawer plays sounds through the same preview, and the clips' lengths and pictures come from its clips (`ClipCatalog`). With no output device the Engine plays to SDL's dummy driver, and the editor says so.
- As in the game, a cue is asked for by its name or a tag under it (the newest ask wins); a cue's `triggers` count too in the editor. A music area is a `trigger` whose kind is under `Music`, asking for that kind; the listener is the first entity holding the role the areas are activated by (`ListenerAreas`).
- Mix files have no editor of their own yet (Edit mix makes the file and shows it in the content drawer).

## References, data and textures

- References (the content drawer's menu, Alt+Shift+R) opens the old graph tab: the file in the middle, what names it to the left and what it names to the right, with the old side panel. `ReferenceIndex` reads every file of the project's content, the project file and the code: a text content file (`.sl` and letters) by `ContentNames`, which takes every content path in it as a file it names and every other word as a tag, matched against the `id` of the `.sldata` definitions; where each name stands is its keys from the top, an object in a list with a `name` standing by that name (`Bell › trigger › kind`). Code names the content paths in its texts, a model the images and buffers beside it.
- Opening a definition (`.sldata`) gives the old Data tab in the context panel: the form of the game's own kind for its `type` (`DefinitionLibrary.GetJson`), held unsaved (`DataDocument`), written back with its `$schema` and `type` first. A kind the game does not declare can't be opened. The Framework has no data tables, so the old table view is not ported.
- Opening an image gives the old texture editor tab: the fields of its `.sltexture` (the content builder's `TextureSettings`) and a preview of what the build makes of it. The Engine has no canvas files, so the canvas part is not ported.

## Other parts

- The content drawer is the old asset browser over an editor-side `ContentManager` on the game's built content: a write, move or delete of a game file goes to the source folder the build manifest names, else to the project's `SourceContent` (a game that copies its content rather than building it), never into the engine's folders. It shows the game's own content, not the engine's or the extensions'. It has folders, filter chips, groups of a character and its files, New, Import and Reimport, rename, move, delete. The editor runs the content builder watching the manifest's folders (`ContentBuildProcess`, stopped with the editor), so a file written there is built into the content the game reads; the courtyard builds its content (`FlickerVoidContent`) for that. New makes scenes, materials, moods, environments, lenses, flows, music and ambiences.
- Project settings list the Engine's config variables (`ConfigurationManager`) and save them to the game's settings file.
- The project's tags (`Tags.sltags`, `ProjectTags`) are counted in every content file under keys that name tags (`ContentTags`), renamed and removed there too.

## Steps still to come

1. Nothing of the editor's own is left (the Day dock, the material, flow, setup, music and data editors, References, the texture editor, model import, New Character and the character tool are done). The old shots lane edited keyed camera shots, which the Framework does not have (cameras switch by cues, and rails are curves), so it is not ported.
- The building, foliage, vehicle, prop and creator panels return with their kits.

## Build and test

- `dotnet run --project Source/Editor -- Samples/Courtyard/Courtyard.slproject` opens the courtyard (`FLICKERVOID_ENGINE` set to the engine's folder). Tests: `Tests/Editor`; the ones that make a game run one at a time (`GameCollection`, NoesisGUI starts on one thread at once) and draw on any GPU, lavapipe too.
