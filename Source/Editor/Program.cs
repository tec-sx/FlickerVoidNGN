using System;

using Avalonia;

namespace Straylight.Editor;

/// <summary>Starts the editor: <c>Straylight.Editor [Game.slproject]</c>.</summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        AppBuilder builder = BuildAvaloniaApp();
        return builder.StartWithClassicDesktopLifetime(args);
    }

    public static AppBuilder BuildAvaloniaApp()
    {
        AppBuilder builder = AppBuilder.Configure<App>();
        builder = builder.UsePlatformDetect();
        builder = builder.WithInterFont();
        return builder;
    }
}
