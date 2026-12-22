using Avalonia.Controls;
using Avalonia.Threading;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Editor.Inspector;

namespace Straylight.Editor.Tests.Inspector;

/// <summary>Shows the real scene inspector on a dock-sized headless surface.</summary>
internal sealed class InspectorViewTestsBuilder : IDisposable
{
    private readonly MainWindowViewModelTestsBuilder _main = new MainWindowViewModelTestsBuilder();

    public Window Show(string rows, string name, double width)
    {
        const string path = "Scenes/Inspect.slscene";
        _main.WithFile(path, "{ \"entities\": [" + rows + "] }");
        MainWindowViewModel main = _main.ViewModel;
        EditorScene scene = main.Viewport.Scene;
        scene.Open(path);
        SceneEntity entity = scene.Find(name)!;
        scene.Selection.Select(entity);
        InspectorView view = new InspectorView();
        view.DataContext = main.Inspector;
        Window window = new Window();
        window.DataContext = main;
        window.Content = view;
        window.Width = width;
        window.Height = 900;
        window.Show();
        Dispatcher.UIThread.RunJobs();
        return window;
    }

    public void Dispose()
    {
        _main.Dispose();
    }
}
