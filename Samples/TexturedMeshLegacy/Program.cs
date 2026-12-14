using FlickerVoid.EngineLegacy.Graphics.Vulkan.Devices;

using FlickerVoid.EngineLegacy.Graphics.Textures;

using FlickerVoid.EngineLegacy.Graphics.Devices;

using FlickerVoid.EngineLegacy.Platform.Windowing;

using FlickerVoid.EngineLegacy.Runtime.Loop;

using FlickerVoid.EngineLegacy.Debug;
using FlickerVoid.Samples.TexturedMeshLegacy;

using Microsoft.Extensions.Logging;

// The stage 3 gate: a textured mesh on Vulkan, in a window, on Windows and Linux.
// Options: "--validation" turns on the Vulkan validation layer, and "--frames <count>" closes the window after that many frames, and "--debug" shows the debug panels.
bool validation = false;
int frameLimit = 0;
bool showDebug = false;
for (int index = 0; index < args.Length; index++)
{
    switch (args[index])
    {
        case "--validation":
            validation = true;
            break;
        case "--debug":
            showDebug = true;
            break;
        case "--frames":
            index++;
            frameLimit = int.Parse(args[index]);
            break;
        default:
            Console.Error.WriteLine($"Unknown option {args[index]}.");
            return 1;
    }
}

using ILoggerFactory loggerFactory = LoggerFactory.Create(static logging => logging.AddSimpleConsole());
GraphicsDeviceOptions options = new() { Validation = validation };
using VulkanGraphicsDevice device = new(options, loggerFactory);
using Game game = new(loggerFactory);
using GameWindow window = new(game, $"FlickerVoid  Vulkan on {device.AdapterName}", 1280, 720);
MeshWindow meshWindow = new();
DebugUi CreateDebugUi(PixelFormat format)
{
    string settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "FlickerVoid", "TexturedMesh");
    DebugUi ui = new(device, window, format, settings);
    ui.AddEngineWindows(game, device);
    ui.Windows.Add(meshWindow);
    ui.LoadLayout();
    if (showDebug)
    {
        ui.Visible = true;
    }

    return ui;
}

using MeshRenderSystem renderer = new(window, device, frameLimit, meshWindow, CreateDebugUi);
game.FrameSystems.Add(renderer);
window.Run();
Console.WriteLine($"Rendered {renderer.Frames} frames with Vulkan on {device.AdapterName}.");
return 0;
