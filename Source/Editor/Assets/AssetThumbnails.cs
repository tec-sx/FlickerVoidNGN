using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using Avalonia.Media.Imaging;
using Avalonia.Threading;

using Straylight.Editor.Game;

namespace Straylight.Editor.Assets;

/// <summary>Shares a preview while tiles show it and retains only the most recently released bitmaps.</summary>
public sealed class AssetThumbnails
{
    public const int WorkerLimit = 2;
    public static AssetThumbnails Shared { get; } = new AssetThumbnails(128);

    private readonly Dictionary<string, Request> _active = new Dictionary<string, Request>(StringComparer.Ordinal);
    private readonly List<Request> _idle = new List<Request>();
    private DispatcherTimer? _timer;
    private bool _scheduled;

    internal AssetThumbnails(int capacity)
    {
        Capacity = capacity;
    }

    public int Capacity { get; }

    public int CachedCount
    {
        get { return _idle.Count; }
    }

    public long CachedBytes
    {
        get { return (long)_idle.Count * ThumbnailSource.Width * ThumbnailSource.Height * sizeof(uint); }
    }

    public int ActiveCount
    {
        get { return _active.Count; }
    }

    /// <summary>Draws what a plant's text grows, in pixels so wide and high, on the UI's thread with the game shown; null while that can't draw.</summary>
    internal Func<string, int, int, PlantPicture?>? PlantPainter { get; set; }

    public int RunningCount { get; private set; }
    public long DecodeCount { get; private set; }

    public static bool Supports(string fileName)
    {
        ReadOnlySpan<char> name = fileName;
        ReadOnlySpan<char> extension = Path.GetExtension(name);
        return extension.Equals(".png", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".jpeg", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".bmp", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".slenv", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".slmat", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".slfoliage", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".glb", StringComparison.OrdinalIgnoreCase)
            || extension.Equals(".gltf", StringComparison.OrdinalIgnoreCase);
    }

    internal void Attach(string path, AssetThumbnailViewModel tile)
    {
        if (!_active.TryGetValue(path, out Request? request))
        {
            request = Take(path);
            _active.Add(path, request);
            request.Pending = true;
            if (_timer == null)
            {
                _timer = new DispatcherTimer();
                _timer.Interval = TimeSpan.FromSeconds(1);
                _timer.Tick += HandleTick;
            }

            _timer.Start();
            Schedule();
        }

        request.Tiles.Add(tile);
        if (request.Ready)
        {
            tile.Show(request.Image);
        }
    }

    internal void Detach(string path, AssetThumbnailViewModel tile)
    {
        Request request = _active[path];
        request.Tiles.Remove(tile);
        if (request.Tiles.Count != 0)
        {
            return;
        }

        _active.Remove(path);
        if (_active.Count == 0)
        {
            _timer!.Stop();
        }

        if (request.Running)
        {
            request.Stop.Cancel();
            return;
        }

        if (request.Image != null)
        {
            request.Ready = false;
            _idle.Add(request);
            if (_idle.Count > Capacity)
            {
                _idle[0].Dispose();
                _idle.RemoveAt(0);
            }
        }
        else
        {
            request.Dispose();
        }
    }

    private Request Take(string path)
    {
        for (int index = _idle.Count - 1; index >= 0; index--)
        {
            Request request = _idle[index];
            if (request.Path == path)
            {
                _idle.RemoveAt(index);
                return request;
            }
        }

        return new Request(this, path);
    }

    internal void Clear()
    {
        foreach (Request request in _idle)
        {
            request.Dispose();
        }

        _idle.Clear();
    }

    private void HandleTick(object? sender, EventArgs args)
    {
        Refresh();
    }

    internal void Refresh()
    {
        foreach (Request request in _active.Values)
        {
            if (!request.Running)
            {
                request.Pending = true;
            }
        }

        Schedule();
    }

    private void Schedule()
    {
        if (!_scheduled && RunningCount < WorkerLimit)
        {
            _scheduled = true;
            Dispatcher.UIThread.Post(Pump, DispatcherPriority.Background);
        }
    }

    // Pull from live tiles after layout, never queue work for a folder or keep a backlog of recycled tiles.
    private void Pump()
    {
        _scheduled = false;
        while (RunningCount < WorkerLimit)
        {
            Request? next = null;
            foreach (Request request in _active.Values)
            {
                if (!request.Pending)
                {
                    continue;
                }

                if (next == null || request.Priority > next.Priority)
                {
                    next = request;
                }

                if (next.Priority == 3)
                {
                    break;
                }
            }

            if (next == null)
            {
                return;
            }

            next.Pending = false;
            next.Running = true;
            RunningCount++;
            Task.Run(next.Read);
        }
    }

    private void Complete(Request request)
    {
        RunningCount--;
        request.Running = false;
        if (request.Stop.IsCancellationRequested)
        {
            request.Dispose();
        }
        else if (request.Retry)
        {
            request.Source = null;
            request.Pixels = null;
            request.Pending = true;
            request.Retry = false;
        }
        else if (request.Changed && request.Source?.PlantText is not null && !PaintPlant(request))
        {
            // The game shown can't draw now, as while it is played: the tile keeps what it has and asks again at the next look.
            request.Source = null;
        }
        else if (!request.Ready || request.Changed)
        {
            Bitmap? old = request.Image;
            if (request.Changed)
            {
                DecodeCount++;
                request.Image = ThumbnailSource.CreateBitmap(request.Pixels);
                request.Pixels = null;
            }

            request.Ready = true;
            foreach (AssetThumbnailViewModel tile in request.Tiles)
            {
                tile.Show(request.Image);
            }

            if (request.Image != old)
            {
                old?.Dispose();
            }
        }

        Schedule();
    }

    private bool PaintPlant(Request request)
    {
        if (PlantPainter is null)
        {
            return false;
        }

        PlantPicture? picture = PlantPainter(request.Source!.PlantText!, ThumbnailSource.Width, ThumbnailSource.Height);
        if (picture is null)
        {
            return false;
        }

        request.Pixels = ThumbnailSource.Pack(picture.Pixels);
        return true;
    }

    private sealed class Request : IDisposable
    {
        private readonly AssetThumbnails _owner;
        internal readonly string Path;
        internal readonly List<AssetThumbnailViewModel> Tiles = new List<AssetThumbnailViewModel>();
        internal readonly CancellationTokenSource Stop = new CancellationTokenSource();
        internal bool Pending;
        internal bool Running;
        internal bool Ready;
        internal Bitmap? Image;
        internal ThumbnailSource? Source;
        internal bool Changed;
        internal bool Retry;
        internal uint[]? Pixels;

        internal Request(AssetThumbnails owner, string path)
        {
            _owner = owner;
            Path = path;
        }

        internal int Priority
        {
            get
            {
                int priority = Ready ? 0 : 2;
                foreach (AssetThumbnailViewModel tile in Tiles)
                {
                    if (tile.InViewport)
                    {
                        return priority + 1;
                    }
                }

                return priority;
            }
        }

        internal void Read()
        {
            try
            {
                Stop.Token.ThrowIfCancellationRequested();
                Changed = Source == null || !Source.IsCurrent();
                if (Changed)
                {
                    Source = new ThumbnailSource(Path, Stop.Token);
                    Pixels = Source.Render();
                    Retry = !Source.IsCurrent();
                }
            }
            catch (Exception exception) when (exception is not OutOfMemoryException)
            {
                // A damaged source or a decoder refusing a file must not stop the rest of the drawer.
                Pixels = null;
                Changed = true;
                if ((exception is IOException && exception is not FileNotFoundException) || exception is UnauthorizedAccessException)
                {
                    Source = null;
                }
            }
            finally
            {
                Dispatcher.UIThread.Post(Finish, DispatcherPriority.Background);
            }
        }

        private void Finish()
        {
            _owner.Complete(this);
        }

        public void Dispose()
        {
            Stop.Dispose();
            Image?.Dispose();
        }
    }
}
