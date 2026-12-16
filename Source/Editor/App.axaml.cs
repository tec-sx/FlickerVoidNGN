using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;

using Straylight.Editor.Projects;
using Straylight.Editor.Shell;

namespace Straylight.Editor;

/// <summary>The editor's application: one main window, which opens the project named on the command line or the last one opened.</summary>
public sealed class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        IClassicDesktopStyleApplicationLifetime? desktop = ApplicationLifetime as IClassicDesktopStyleApplicationLifetime;
        if (desktop is not null)
        {
            RecentProjects recent = new RecentProjects(RecentProjects.DefaultFile);
            MainViewModel model = new MainViewModel(recent);
            MainWindow window = new MainWindow();
            window.DataContext = model;
            desktop.MainWindow = window;
            string? project = FindProject(desktop.Args, recent);
            if (project is not null)
            {
                model.Open(project);
            }
        }

        base.OnFrameworkInitializationCompleted();
    }

    private static string? FindProject(string[]? args, RecentProjects recent)
    {
        if (args is not null && args.Length > 0)
        {
            return args[0];
        }

        if (recent.Paths.Count > 0 && System.IO.File.Exists(recent.Paths[0]))
        {
            return recent.Paths[0];
        }

        return null;
    }
}
