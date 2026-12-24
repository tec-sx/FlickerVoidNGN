# FlickerVoidNGN

FlickerVoid Engine: a C# game engine for narrative games with an orthographic 2.5D look, built on .NET 10 and Vulkan, with an Avalonia editor for Windows and Linux.

It grows alongside the Unreal project [FlickerVoid](https://github.com/tec-sx/FlickerVoid), whose gameplay it ports. The engine is built in four levels, each with its document: [Engine](Docs/Engine.md), [Framework](Docs/Framework.md), [Extensions](Docs/Extensions.md) and [Kits](Docs/Kits.md); the editor's is [Editor](Docs/Editor.md).

## Build

Requires the .NET 10 SDK.

```
dotnet build FlickerVoidNGN.slnx
dotnet test --solution FlickerVoidNGN.slnx
```

Or with the build script, which builds the solution in Debug unless told otherwise: `.\build.ps1 --Release` on Windows, `./build.sh --release` on Linux (`--Debug` and `--Release`, in any case).

Samples are a solution of their own that references the engine:

```
dotnet build Samples/Straylight.Samples.slnx
```

The game, [Bleeders](https://github.com/tec-sx/Bleeders), lives in its own repository and builds against the engine `FLICKERVOID_ENGINE` names.

A project outside this repository finds the engine through the `FLICKERVOID_ENGINE` environment variable. On Windows, `setx FLICKERVOID_ENGINE C:\path\to\FlickerVoidNGN` sets it for new terminals and IDEs.

## A new game

```
straylight new Harbour --extensions Character,Terrain --modules Interaction,Dialogue
```

makes the folder `Harbour`, a game with a floor, a light and a camera, and those of the engine's extensions and kits switched on. `straylight` stands in this folder: call it by its path or add the folder to the `PATH`. What the game is made of stands in its `Source/Game/Config/Build.props`, to be changed by hand from then on; [Kits](Docs/Kits.md) tells how kits are copied and compared.

## In an IDE

A game's data, settings, input map and tags are checked, completed and explained as they are written, by the schemas its build makes. VS Code does it by itself in the game's folder. Visual Studio needs the engine's extension:

```
dotnet build Source/Tools/VisualStudio -c Release
```

on Windows writes `artifacts/bin/Straylight.Tools.VisualStudio/release/Straylight.Tools.VisualStudio.vsix`, to be opened once with Visual Studio (2022 17.14 or 2026) closed. GitHub makes the same file whenever the extension changes: the workflow "Visual Studio extension" has it among its artifacts.
