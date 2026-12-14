using System.Globalization;
using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Debug;
using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Hosting;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.Samples.CrowdLegacy;

using Microsoft.Extensions.Logging;

// Walks a crowd of foxes on a plane, the animation system's stress scene: --count of them (2,000 by default), the first --full
// (20) posed into buffers of their own and the rest drawn as instanced skins, skinned as they are drawn. F1 shows the debug
// interface with the crowd's panel (how many walk and how many are posed in full) and the engine's Animation page (time per
// phase, characters by how they are posed and drawn, and the bytes of their skins); --debug starts with it shown.
// Usage: Crowd [--count <n>] [--full <n>] [--frames <count>] [--validation] [--debug].
int count = 2_000;
int full = 20;
int frameLimit = 0;
bool validation = false;
bool showDebug = false;
for (int index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case "--count":
            index++;
            count = int.Parse(args[index], CultureInfo.InvariantCulture);
            break;
        case "--full":
            index++;
            full = int.Parse(args[index], CultureInfo.InvariantCulture);
            break;
        case "--frames":
            index++;
            frameLimit = int.Parse(args[index], CultureInfo.InvariantCulture);
            break;
        case "--validation":
            validation = true;
            break;
        case "--debug":
            showDebug = true;
            break;
        default:
            Console.Error.WriteLine($"Unknown option {args[index]}.");
            return 1;
    }
}

using ILoggerFactory loggerFactory = LoggerFactory.Create(static logging => logging.AddSimpleConsole());
HostOptions hostOptions = new() { Scene = "Scenes/Crowd.fvscene", FrameLimit = frameLimit, Validation = validation };
using SceneHost host = new(hostOptions, loggerFactory, "FlickerVoid  Crowd  (F1 for the crowd's and the animation's panels)");
Game game = host.Game;
Entity camera = game.World.Create(new Transform(), new Camera());
CrowdSystem crowd = new(game.World, camera) { Count = count, Full = full };
game.FrameSystems.Add(crowd);
SceneRenderSystem renderer = host.Start(CreateDebugUi);

DebugUi CreateDebugUi(PixelFormat format, SceneRenderer sceneRenderer)
{
    string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
    string settings = Path.Combine(data, "FlickerVoid", "Crowd");
    DebugUi ui = new(host.Device, host.Window, format, settings);
    ui.AddEngineWindows(game, host.Device);
    ui.AddRenderingWindows(sceneRenderer, game.World);
    AnimationWindow? animation = ui.AddAnimationWindow(game, sceneRenderer);
    CrowdWindow crowdWindow = new(crowd) { IsOpen = true, DefaultPosition = new Vector2(820, 30) };
    ui.Windows.Add(crowdWindow);
    ui.LoadLayout();
    if (animation is not null)
    {
        animation.IsOpen = true;
        animation.DefaultPosition = new Vector2(820, 140);
    }

    ui.Visible = showDebug;
    return ui;
}

host.Run();
AnimationSystem animationSystem = game.Services.GetService<AnimationSystem>()!;
AnimationStatistics statistics = animationSystem.Statistics;
double milliseconds = renderer.AverageFrameTime.TotalMilliseconds;
Console.WriteLine($"Walked {statistics.Characters} characters, {crowd.Full} posed in full, for {renderer.Frames} frames on {host.Device.AdapterName}: {milliseconds:0.00} ms a frame, {statistics.Total:0.00} ms of it animating.");
return 0;
