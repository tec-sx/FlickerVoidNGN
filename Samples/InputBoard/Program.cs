using System;

using Straylight.Engine;
using Straylight.Engine.Managers.Graphics;
using Straylight.Engine.Managers.Graphics.Devices;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Engine.Services.Logging;

namespace Straylight.Samples.InputBoard;

/// <summary>
/// The first program on the Straylight Engine: a window whose board lights up with what the keyboard, the mouse and a gamepad do.
/// <c>--frames N</c> closes it after N frames, <c>--validation</c> turns on Vulkan's validation.
/// </summary>
public static class Program
{
    public static int Main(string[] args)
    {
        int frameLimit = 0;
        bool validation = false;
        for (int index = 0; index < args.Length; index++)
        {
            if (args[index] == "--frames" && index + 1 < args.Length)
            {
                frameLimit = int.Parse(args[index + 1]);
                index++;
            }
            else if (args[index] == "--validation")
            {
                validation = true;
            }
        }

        EngineOptions options = new EngineOptions();
        options.Log.Outputs = LogOutputs.ForProgram("InputBoard");
        options.Log.WriteBehind = true;
        options.Input = true;
        options.Graphics = new GraphicsOptions();
        options.Graphics.Window = new WindowOptions();
        options.Graphics.Window.Title = "Straylight: input board";
        options.Graphics.Device.Validation = validation;

        EngineCore engine;
        try
        {
            engine = EngineCore.Create(options);
        }
        catch (GraphicsUnavailableException exception)
        {
            Console.Error.WriteLine(exception.Message);
            return 1;
        }

        InputBoard board = new InputBoard(engine);
        int frames = 0;
        while (engine.BeginFrame())
        {
            board.Update();
            board.Draw();
            engine.EndFrame();
            frames++;
            if (frameLimit > 0 && frames >= frameLimit)
            {
                engine.RequestExit();
            }
        }

        engine.Dispose();
        Console.WriteLine("Closed after " + frames + " frames.");
        return 0;
    }
}
