using System.Diagnostics;

using Avalonia.Controls;
using Avalonia.Threading;

using Straylight.Editor.Assets.Tests.Models;

namespace Straylight.Editor.Assets.Tests;

/// <summary>Source assets and a single recyclable tile on the headless editor's UI thread.</summary>
internal sealed class AssetThumbnailsTestsBuilder : IDisposable
{
    private readonly string _folder = Path.GetRandomFileName();
    private readonly Window _window;

    public AssetThumbnailsTestsBuilder()
    {
        Directory.CreateDirectory(_folder);
        Tile = new AssetThumbnailView(Cache);
        _window = new Window { Width = 104, Height = 78, Content = Tile };
        _window.Show();
    }

    public AssetThumbnails Cache { get; } = new AssetThumbnails(2);
    public AssetThumbnailView Tile { get; }

    public AssetEntry Write(string name, string contents)
    {
        string path = Path.Combine(_folder, name);
        File.WriteAllText(path, contents);
        return Entry(name);
    }

    public AssetEntry Model()
    {
        TestModel model = new TestModel();
        model.WithPart("Body", 1);
        string path = Path.Combine(_folder, "Model.glb");
        model.Write(path);
        return Entry("Model.glb");
    }

    public AssetEntry Image()
    {
        string path = Path.Combine(_folder, "Tile.png");
        byte[] png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAIAAAABCAYAAAD0In+KAAAADklEQVR4nGP4z8AAQv8BD/kD/YURmXYAAAAASUVORK5CYII=");
        File.WriteAllBytes(path, png);
        return Entry("Tile.png");
    }

    private AssetEntry Entry(string name)
    {
        string path = Path.Combine(_folder, name);
        string fullPath = Path.GetFullPath(path);
        AssetType type = AssetTypes.Find(name);
        return new AssetEntry(name, name, type) { Thumbnail = fullPath };
    }

    /// <summary>Lets the work that runs end, whether or not the tile has its picture.</summary>
    public void Wait()
    {
        Stopwatch limit = Stopwatch.StartNew();
        do
        {
            Dispatcher.UIThread.RunJobs();
            Thread.Sleep(1);
        }
        while (Cache.RunningCount > 0 && limit.ElapsedMilliseconds < 5000);
    }

    public void Settle()
    {
        Stopwatch limit = Stopwatch.StartNew();
        do
        {
            Dispatcher.UIThread.RunJobs();
            if (Cache.RunningCount == 0 && !Tile.Preview.IsLoading)
            {
                return;
            }

            Thread.Sleep(1);
        }
        while (limit.ElapsedMilliseconds < 5000);
        throw new TimeoutException("Thumbnail work did not settle.");
    }

    public void Dispose()
    {
        _window.Close();
        Settle();
        Cache.Clear();
        Directory.Delete(_folder, true);
    }
}
