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
dotnet build Samples/FlickerVoid.Samples.slnx
```

The game, [Bleeders](https://github.com/tec-sx/Bleeders), lives in its own repository and builds against the engine `FLICKERVOID_ENGINE` names.

A project outside this repository finds the engine through the `FLICKERVOID_ENGINE` environment variable. On Windows, `setx FLICKERVOID_ENGINE C:\path\to\FlickerVoidNGN` sets it for new terminals and IDEs.

