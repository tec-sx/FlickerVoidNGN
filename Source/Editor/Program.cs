using Avalonia;

using Straylight.Editor;
using Straylight.Editor.Persistence.Projects;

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
    catch (Exception exception) when (exception is InvalidDataException or ProjectBuildException or IOException)
    {
        Console.Error.WriteLine(exception.Message);
        return 1;
    }
}

App.StartOptions = options;
App.StartProject = project;
AppBuilder.Configure<App>()
    .UsePlatformDetect()
    .WithInterFont()
    .StartWithClassicDesktopLifetime(args);
return 0;
