# FlickerVoidNGN

FlickerVoid Engine: a C# game engine for narrative games with an orthographic 2.5D look, built on .NET 10 and Vulkan, with an Avalonia editor for Windows and Linux.

It grows alongside the Unreal project [FlickerVoid](https://github.com/tec-sx/FlickerVoid), whose gameplay it ports. See [Docs/Plan.md](Docs/Plan.md) for the decisions and the roadmap.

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

## New projects

Set `FLICKERVOID_ENGINE` to the engine repository's folder, then create a project from the template (project names are C# identifiers, without spaces):

```
dotnet new install ./Templates/ProjectLegacy
dotnet new flickervoid -n MyGame -o ~/Documents/FlickerVoid/MyGame --engine "$FLICKERVOID_ENGINE"
dotnet build ~/Documents/FlickerVoid/MyGame/MyGame.slnx
```

A new project has the same build scripts (`.\build.ps1 --Release`, `bash build.sh --release`), which build its solution and the engine it uses.

On Windows, pass `--engine %FLICKERVOID_ENGINE%`. The project's solution has an Engine folder listing the engine's modules from that folder, so engine classes can be edited from the project and the changes land in the engine repository. Builds always use the engine `FLICKERVOID_ENGINE` names.
