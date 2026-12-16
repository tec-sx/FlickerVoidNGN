# Editor

`Source/Editor` (`Straylight.Editor`) is the editor on the Straylight Framework, an Avalonia program. Its core is what the kits' editor UI builds on: a project, a scene's outline, the content, an inspector and a viewport with gizmos and Play. The old editor (`Source/EditorLegacy`) is kept only as a reference for what comes next.

## Projects

- A project is a `.slproject` JSON file: `name`, `game` (the game's C# project), `content` (its source content folder, `Content` by default) and `startScene`. Paths are relative to the file.
- Opening a project builds the game (`dotnet build -c Debug -p:UseAppHost=false`, off the window's thread), loads its assembly and makes its `GameSetup` (`GameLoader`). The Straylight assemblies the editor holds serve the game; the game's other assemblies and its native libraries are found in its output folder (the native ones are loaded ahead, so packages that open them by name find them).
- `RecentProjects` keeps the last ten project files in the user's local application data (`Straylight/Editor/RecentProjects.txt`); the editor opens the one named on its command line, else the last one.

## Scenes and the inspector

- `SceneDocument` holds a scene file whole as JSON, so components the editor knows nothing of stay as they are; `SceneEntity` is one entry (id, name, parent, components). Each change raises `Version`; `Save` writes the file into the content folder, two spaces a level.
- Every change is a step that can be undone (Ctrl+Z, Ctrl+Y or Ctrl+Shift+Z): the document keeps the scene's text before it, at most `MostSteps` (200), and the changes of one source (a field as it is typed in, a gizmo's drag) make one step (`BeginEdit(source)`, `EndEdit`). `Add` (a new entity with a place, the outline's + or Ctrl+Shift+N, at the camera's point, beside the chosen one), `Duplicate` (Ctrl+D, with what hangs under it, new ids after the scene's highest), `Remove` (Delete, with what hangs under it) and `SetParent` (the inspector's parent list; the local place is kept, a loop refused) change the entries; `SetPosition`, `SetRotation`, `SetScale` write the transform (4 decimals, 6 for a turn).
- Scenes opened from the content browser (double click a `.slscene`) stay open with their changes until saved; Ctrl+S saves the one shown. The browser lists the content folder, folders first, hidden ones left out (`ContentNode`).
- The window's keys (`MainWindow`) work while no text box has the focus and no game plays.
- The outline lists the entities under their parents (`OutlineNode`). The inspector shows the chosen entity's name and a card per component, its fields made from the JSON by kind (`FieldReader`): numbers, switches, texts, rows of two to four numbers (`VectorField`, X Y Z in the axes' colours), objects as indented groups, and anything else as JSON text, kept out of the file while it is no JSON. A field writes back into the scene as it is edited.

## Viewport

- `EditorView` makes the game through its setup with no window, sound or input, never playing, and draws through a view of its own (`RenderManager.CreateView`, off screen) from the editor's camera; the main view is left disabled. The open scene is read from a memory file source laid last over the game's, so an edit shows before it is saved: each new version is written there and the scene loaded again. The view takes the game's renderer settings (ray tracing, reconstruction, upscaling, probes, local lights, depth fades), the sky and the mood Direction builds, and keeps its temporal history from frame to frame, cut only when the scene is reloaded or the view resized.
- Each frame the picture is copied to a readback buffer and into an Avalonia bitmap (`ViewportControl`, about 60 times a second). This copy is the first iteration's way; sharing the texture with Avalonia's compositor, as the old editor did, comes later.
- The gizmo (`TransformGizmo`): Q selects only, W moves along the world's axes, E turns about them (rings), R scales along the entity's own axes or all three from the box in the middle; the overlay buttons at the viewport's top left choose too. Its handles reach 90 pixels whatever the zoom; an axis pointing at the camera, or a ring seen edge on, is hidden. Ctrl while dragging snaps (0.25 m, 15 degrees, tenths). A drag moves the entity in the game at once (`EditorView.ShowLive`) and loads the scene again when it ends; for an entity under another the world drag is turned into its local place and turn.
- Play (the button at the top, Ctrl+P): the game plays from the scene as shown, by the real clock, through its own main view at the viewport's size (`RenderManager.ResizeMainView`), so its cameras, interface and debug page show; the viewport's mouse, wheel, keys (by their place, `ViewportKeys`) and typed text are the game's. Stop, or the game asking to end (its quit key), makes the game anew from the scene, so nothing the play changed stays. Edits are not shown while playing.
- `OrbitCamera`: circles a point as a boom does (yaw, pitch, distance), orthographic by default; Alt and the left button turn it, Alt and the middle slide the point, Alt and the right (drag right or down) or the wheel come nearer, F frames the chosen entity (`CameraGesture`). A left click without Alt picks: the first body a physics ray hits, else the entity whose place is seen nearest the click within 24 pixels (`EditorView.Pick`).

## Build and test

- `dotnet run --project Source/Editor -- Samples/Courtyard/Courtyard.slproject` opens the courtyard. Tests: `Tests/Editor` (the viewport's tests draw a box on any GPU, lavapipe too).
