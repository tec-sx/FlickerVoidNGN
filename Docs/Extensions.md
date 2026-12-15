# The Framework extensions

The level above the Straylight Framework (`Docs/Framework.md`) and below the kits and the game. The Framework holds the tools to make a game and controls nothing yet; an extension is a system made of those tools that a game switches on, such as the music. A kit is a ready set-up for one kind of game, copied into the game and changed there (pre-set triggers, objects and logic a designer drags in or a programmer rewrites). The Engine and the Framework are the foundation that does not move; extensions, kits and the game are where code changes.

The levels and the sort of each part between them are in the project's shared files (`engine-replan/framework/boundary/02-Boundary.pdf`).

## Extensions

| Extension | Namespace | Holds | Built |
| --- | --- | --- | --- |
| Music | `Straylight.Extensions.Presentation.Music` | `MusicExtension`, `MusicPlayer`, `MusicLibrary`, `MusicStatistics`, `MusicArrangement`, `MusicLayer`, `MusicClip`, `MusicFill`, `MusicFillKindType`, `MusicCue`, `MusicCueEnterType`, `MusicCueLeaveType`, `MusicMarker`, `MusicShot`, `MusicEvent`, `MusicEventType`, `MusicStackEntry`, `MusicSequencer`, `MusicSequence`, `MusicVoiceStart`, `MusicVoiceStop`, `MusicLengths`, `MusicScatterPicker`, `MusicScatterOrderType`, `MusicSection`; the scene kind `sceneMusic`; the effects `askMusic`, `releaseMusic`, `playMusic` and `playMusicShot` | yes |

The others come in the agreed order: Character (a base with all the walking, with Biped, Quadruped and Volant on it) with the actor design, after the Framework's direction; then Camera and Environment, after its input and interface.

## Rules

- **One level above the Framework.** An extension references the Framework's projects and may reach the Engine itself; nothing below references an extension, and the Framework knows none.
- **Switched on by being listed.** An extension is a `GameModule`: a game that wants it references its project and lists it in `GameOptions.Modules`, so only the extensions a game uses are built into it. Modules load in the order the game lists them, one that uses another after it.
- **What an extension uses, its project says.** An extension built on a simpler one references that one's project; there is no `Requires` list. Extensions that cannot be in one game together will be marked when the first such pair appears.
- **It keeps the Framework's discipline.** The same build rules (below) and the same speed: tables, no allocation in a frame, no virtual call per row.
- **Names may loosen.** Higher levels may name things the way the people who make games think of them (a stage, a studio, an atelier); the Engine and the Framework keep technical names.

## Layout

- `Source/Extensions/<Branch>/<Name>/Straylight.Extensions.<Branch>.<Name>.csproj`, the branch being the Framework's (`Gameplay`, `Presentation`, `Interface`): `Source/Extensions/Presentation/Music/Straylight.Extensions.Presentation.Music.csproj` references the game object, Audio, Physics (its areas), the root, the Engine's services and its sound manager.
- Tests mirror the sources under `Tests/Extensions` (`Tests/Extensions/Presentation/Music/Straylight.Extensions.Presentation.Music.Tests.csproj`, which mixes without a device and listens to the samples).

## Build settings

`Source/Extensions/Directory.Build.props` and `Source/Extensions/.editorconfig` give every extension the Framework's settings: no implicit usings, unsafe code allowed, AOT compatible, locals not cleared (`SkipLocalsInit`, through the linked `ExtensionsModule.cs`), the same analyzers as errors, and the Engine's `BannedSymbols.txt`.

## Music

- **`MusicExtension`** (`Name` "Music") declares, as it loads: the tag `Music`, under which physics areas are music areas (`AreaKind`); and, when the game has Audio, the `MusicLibrary` (`Library`), the `MusicPlayer` (`Player`), the scene kind `sceneMusic` (order 52), the effects, its save section (`music`, version 1) and its system, in the frame's `Settled` place. A game without Audio (no presentation, or an Engine with no sound manager) gets the kind left out and the effects doing nothing, so the same scenes and scripts load, and `Player` and `Library` are null. `Unload` takes the system out of the frame, stops every voice the music plays at once and lets the library go. Its random is the game's seed mixed with its own number.
- **The frame**: the music's system runs after the frame's end, so a scene that a load or a travel brought is heard from that frame, and before Audio. While simulating it asks and releases the music areas physics says were entered and left (`Triggers.Entered`, `Left`, kinds under `Music`); then the player decides the bars ahead with the frame's real seconds. It runs while editing and while paused, so the music plays in the editor and under a menu.
- **`MusicLibrary`** reads each `.slmusic` once through the Engine's resource manager (`Find`); a file that can't be read is told once and answers null, and a changed `.slmusic` makes it forget every arrangement. The sounds arrangements name come from Audio's library (`FindClip`, `FindSound`) as they are played.
- **Arrangements** (`.slmusic`, `MusicArrangement`): a tempo and meter making a grid of beats, bars and phrases (`tempo` 0 makes one with no grid, on the hours of the day, for ambience), `bus`, `gain`, `tempoFromBelow`, and layers of clips (`MusicLayer`: clips placed by bar and length and looped within them, `fills` in and out for a cue, its own `tempo` that its files are stretched from, `gain`, `bus`, `triggers` and `when` conditions that want it, `fadeIn`, `fadeOut`, and a `scatter` of sounds thrown about the ears in its clips' bars or hours), cues (`MusicCue`: a named stretch of bars that loops, left on a bar or a phrase's end and entered at its start or the same place), markers (`MusicMarker`: a tag told as a bar is passed) and shots (`MusicShot`: a sound played on its next block once triggered). Names of cues, markers and shots are tags.
- **`MusicPlayer`**: a sample-accurate sequencer (`MusicSequencer`) per arrangement sends what starts and stops a lookahead (1,024 frames) ahead of the sound heard, on Audio's buses through the Engine's sound manager; loops are played by Audio's `ClipPatternSource` voices, on its bar grid (`Tempo`), and clips at other tempos are stretched once (`TimeStretch`). It keeps a row for each voice slot it plays on and lets it go when the sound manager tells the voice finished, its loop reader going back to a pool. Each bus has a stack: `Play` takes the top's place on its next bar, `Push` holds the one below (a menu's song over the level's) and `Pop` continues it where it stopped, `Stop` ends on a bar and `StopNow` at once. **Asks** pick the cue: `Ask(tag)` and `Release(tag)` from scripts and music areas (asked while someone they notice stands in them), the newest ask under a cue's name choosing it (the deepest name where several match); `SetCue(tag, bus)` sets one over the asks; a layer is on while it has no triggers or one is asked, and its `when` holds (about the ears' entity, Audio's `Listener`). `Trigger(tag)` and asking a tag under a shot's name fire shots. `Events` (`MusicEvent`: cues queued and started, markers, beats, shots queued, started, ended and dropped) are what happened up to the last update, kept until the next. `GetCurrent`, `GetCue`, `GetQueuedCue`, `GetPosition` (bar and beat), `IsLayerOn`, `GetStack`, `CountArrangements`, `Voices`; `GetStatistics` (`MusicStatistics`) counts the voices, the arrangements on every stack and the stretched clips.
- **Scene kind**: `"sceneMusic": { "music": "Music/Street.slmusic", "ambience": "Music/StreetAmbience.slmusic" }`, played while the scene plays, stopped when the last scene with music leaves.
- **Effects**: `askMusic` and `releaseMusic` (`"tag"`), `playMusic` (`"music"`) and `playMusicShot` (`"shot"`); one without what it names is a problem of its file.
- **Saves** keep the asks scripts made and each bus's stack with the bar it is at; area asks are asked again by the areas.
- `Samples/Courtyard` lists the Music extension before its kit; its yard's ambience (`Music/Yard.slmusic`, wind and evening birds) plays through it.
