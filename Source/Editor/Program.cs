using Avalonia;

using Straylight.Editor;
using Straylight.Editor.Persistence.Projects;
using Straylight.Engine.Services.Resources;

// The Straylight editor. Usage: Straylight.Editor [<project.slproject>] [--scene <scene>] [--validation].
// A project is built first (its game builds its content), then the editor opens its startup scene; with none, the picker.
EditorOptions? options = EditorOptions.Parse(args, out string? error);
if (options is null)
{
    Console.Error.WriteLine(error);
    return 2;
}

EditorProject? project = null;
if (options.Project is not null)
{
    Console.WriteLine("Building " + options.Project + "...");
    try
    {
        DotnetProjectBuilder builder = new DotnetProjectBuilder();
        project = EditorProject.Open(options.Project, builder, null);
        string recentFile = RecentProjects.GetDefaultFile();
        RecentProjects recent = new RecentProjects(recentFile);
        recent.Add(options.Project);
    }
    catch (Exception exception) when (exception is InvalidDataException or ProjectBuildException or IOException or ResourceException)
    {
        Console.Error.WriteLine(exception.Message);
        return 1;
    }
}

App.StartOptions = options;
App.StartProject = project;
// Avalonia runs on Vulkan, as the engine does, so the viewport shows the engine's shared texture without a copy through the CPU.
Win32PlatformOptions win32 = new Win32PlatformOptions();
win32.RenderingMode = new Win32RenderingMode[] { Win32RenderingMode.Vulkan };
X11PlatformOptions x11 = new X11PlatformOptions();
x11.RenderingMode = new X11RenderingMode[] { X11RenderingMode.Vulkan };
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .WithInterFont()
    .With(win32)
    .With(x11)
    .StartWithClassicDesktopLifetime(args);
return 0;
