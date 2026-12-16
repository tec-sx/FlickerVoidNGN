# Editor

`Source/Editor` (`Straylight.Editor`) is the old editor (`Source/EditorLegacy`) moved onto the Straylight Framework: the same window, layout, styles, XAML views, gizmo, grid, icons and keys, with only its bindings to the game rewritten. The kits' editor UI builds on it. The old editor's panels come back in steps (below); `Source/EditorLegacy` stays as the reference for them.

## Projects

- A project is a `.slproject` JSON file: `name`, `game` (the game's C# project), `content` (its source content folder, `Content` by default), `startScene` and `splash`. Paths are relative to the file. `EditorProject` reads it; `SourceContent` is where scenes are saved, `ContentFolder` the built content beside the game.
- Opening a project builds the game (`DotnetProjectBuilder`, `-p:UseAppHost=false`, needs `FLICKERVOID_ENGINE`), then `GameCode` loads the built assembly apart (a collectible `GameLoadContext`, native libraries of its packages loaded first) and finds its `GameSetup`. Each game the editor starts gets a new setup from it. The compile button builds again and replaces the code (`GameCompiler`); edits stay.
- The project picker and the recent list are the old editor's.

## Scenes

- `SceneDocument` holds a scene file whole as JSON, so components the editor knows nothing of stay as they are; `SceneEntity` is one entry (id, name, parent, components). `EditorScene` is the old editor's edited scene over it: add, duplicate (with what hangs under it, free names, new ids), delete, rename, nest (a loop refused, the world place kept), folders, templates, hide, components and places. Every edit is a step of the old `UndoHistory` (`EntryStep` for one entry, `EntitiesStep` for an add or a delete); a drag is one group.
- The game shows the scene through `EditorView`: the game made with no window, sound or input, drawn through an off-screen view of its own from the editor's camera, the main view disabled. The edited scene is laid last as a memory file, so an edit shows before it is saved; a drag moves the entity in the game at once (`ShowLive`). The view takes the game's renderer settings and Direction's mood; the View card's switches (sky, local lights, probes, live probes, ray tracing, depth fades) change only this view.
- Each frame the picture is copied to a readback buffer and into the viewport's bitmap.

## Viewport

- The old gizmo, grid, icons and overlay passes, on the Engine's `GraphicsDevice` and `ResourceManager`; their shaders and icons build to `Content/Editor`. The gizmo keeps its plane handles; W, E, R, Q and the overlay buttons choose the mode.
- Camera: Alt and the left button orbit, Alt and the middle pan, Alt and the right or the wheel zoom; F frames.
- A click picks the nearest of the physics hit and the mesh boxes the ray meets, else the entity whose place is seen nearest within 24 pixels, such as a light (`EditorView.Pick`); icons are hit first.
- Play (the top bar's button, Ctrl+P): the game plays from the scene as shown, by the real clock, through its own main view at the viewport's size, with the viewport's input; Stop (the button or Shift+Escape) makes the game anew from the scene, so nothing the play changed stays. Edits are not shown while playing.

## Day dock

- The strip's Day tab (or a double-click on a `.slenv`) opens the old Day dock under the viewport on the environment the scene's `sceneEnvironment` names: the values of the world's light under Sun, Sky, Fog, Weather and Grade, shown at the cursor's hour over the mood's defaults; editing one writes a key at the quarter hour; the eye shows its curve or colour strip; the clock plays the day on.
- `EnvironmentCurves` reads and writes the extension's `.slenv` format (`values`, keys with `time`, `value`, `ease`, `in`, `out`) with the old editor's curves (`Core/Curves`). Edits are held unsaved in the content (`EnvironmentDocument`, one undo step each) and reach the game at once (`EditorScene.ShowFile`, laid in the view's memory source, kept through a restart). The hour goes to the world clock (`EditorScene.SetHour`); an environment other than the scene's is shown in its place without changing the file (`EnvironmentOverride`).

## Material editor

- The project menu's Materials (or a double-click on a `.slmat`) opens the old material editor in a document tab: the tree of masters and materials, each under the one it is an instance of; the parent and a row per parameter (the scene shader's from the built `Engine/Rendering/Scene.slparams`, then the master's), greyed while kept from a parent; New and New instance.
- Files are read as the engine reads them (`MaterialFiles` over the Engine's `MaterialJson`) through `MaterialLibrary`: the project's content, unsaved edits included, then the game's built content. The engine's masters and materials (`Engine/...`) are only read: picking one offers New instance. Edits are held unsaved (`MaterialDocument`, one undo step each) and reach the game at once, as environments do.
- The preview (`MaterialPreview`) is drawn by the edited game's own renderer: a scene of the editor's (sphere, cube, plane and two lamps, models from `PreviewMeshes`) loaded apart on the last layer and drawn by a view of its own for one still frame (`EditorView.RenderApart`), read back; Day, Night and Indoors set the view's mood and the engine's reflection panoramas. Drag turns the shape, right-drag the light. Nothing is drawn while the game plays.

## Flow editor

- A double-click on a `.slflow` opens the old graph editor in the file's document tab: the canvas (pan, zoom, minimap, F to frame), nodes coloured by what they do (`FlowNodeLook`), wires dragged from pin to pin, Shift+A or a wire dropped on empty space for the Add menu (the root's kinds under Flow, the game's and its extensions' under Game, from `FlowNodeTypes`); the side column shows the selected node's values and the list of every node.
- The file is edited as JSON in place (`FlowDocument`, `FlowGraphViewModel`), so a node keeps every value the game reads, and its fields are the inspector's JSON fields (`JsonFieldValue` over `FlowNodeRoot`), nested objects included. A node's place is kept as its `x` and `y`, which the game ignores; a file written by hand is laid out left to right until a node is moved. A link names its output only when the kind has more than one (`branch`: `true`, `false`). Edits are held unsaved, one undo step each, and reach the game at once.

## Model import

- Importing or reimporting a glTF model opens the old import popup over the viewport (board 14): one model at a time with its mesh, normals, size, levels of detail, skeleton (its own rig or a skeleton file, by joints matched) and takes kept as clips, then Import (or Reimport) or Cancel, which puts every file back. The popup reads the model's facts from the glTF itself (`ModelFacts`) and writes its `.slimport` (the Builder's `ModelImportSettings`); kept takes become `.slclip` files.
- The preview (`ModelPreview`) is the built model in a scene of the editor's loaded apart, drawn by the edited game's renderer (`PreviewStage`, shared with the material preview): a rigged model by an animator playing the take (real time, so it plays while the game is still), else a mesh look; its bones are painted over the picture (`PreviewPainter`).

## Other parts

- The content drawer is the old asset browser over an editor-side `ContentManager` on the game's built content: a write, move or delete of a game file goes to the source folder the build manifest names, else to the project's `SourceContent` (a game that copies its content rather than building it), never into the engine's folders. It shows the game's own content, not the engine's or the extensions'. It has folders, filter chips, groups of a character and its files, New, Import and Reimport, rename, move, delete. The editor runs the content builder watching the manifest's folders (`ContentBuildProcess`, stopped with the editor), so a file written there is built into the content the game reads; the courtyard builds its content (`FlickerVoidContent`) for that. New makes scenes, materials, moods, environments, lenses, flows, music and ambiences.
- Project settings list the Engine's config variables (`ConfigurationManager`) and save them to the game's settings file.
- The project's tags (`Tags.sltags`, `ProjectTags`) are counted in every content file under keys that name tags (`ContentTags`), renamed and removed there too.

## Steps still to come

1. Character and animation tools: the model import popup, New Character, clip and setup editors (the Day dock, the material and flow editors are done).
2. Music editor and the sound preview.
- The building, foliage, vehicle, prop and creator panels return with their kits.

## Build and test

- `dotnet run --project Source/Editor -- Samples/Courtyard/Courtyard.slproject` opens the courtyard (`FLICKERVOID_ENGINE` set to the engine's folder). Tests: `Tests/Editor`; the ones that make a game run one at a time (`GameCollection`, NoesisGUI starts on one thread at once) and draw on any GPU, lavapipe too.
