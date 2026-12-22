using Avalonia.Threading;

namespace Straylight.Editor.Assets;

/// <summary>The drawer and the command palette share one set of file groups per source folder.</summary>
public sealed partial class AssetBrowserViewModel
{
    private readonly Dictionary<string, IReadOnlyList<AssetEntry>> _folders = new Dictionary<string, IReadOnlyList<AssetEntry>>(ContentManager.PathComparer);
    private readonly Dictionary<FileSystemWatcher, AssetCatalog> _watchers = new Dictionary<FileSystemWatcher, AssetCatalog>();
    private readonly HashSet<string> _changes = new HashSet<string>(ContentManager.PathComparer);
    private bool _treeChanged;
    private bool _watching;
    private CancellationTokenSource? _scan;

    public event Action? IndexChanged;

    internal void StartIndex()
    {
        if (_watching)
        {
            return;
        }

        PropertyChanged += ResumeChanges;
        _watching = true;
        foreach (AssetCatalog catalog in _catalogs)
        {
            if (!Directory.Exists(catalog.Root))
            {
                continue;
            }

            FileSystemWatcher watcher = new FileSystemWatcher(catalog.Root);
            watcher.IncludeSubdirectories = true;
            watcher.Created += HandleSourceChange;
            watcher.Changed += HandleSourceChange;
            watcher.Deleted += HandleSourceChange;
            watcher.Renamed += HandleSourceRename;
            watcher.Error += HandleSourceError;
            _watchers.Add(watcher, catalog);
            try
            {
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException)
            {
                _watchers.Remove(watcher);
                watcher.Dispose();
                Status = "Could not watch " + catalog.Root + ". Refresh Content manually. " + error.Message;
            }
        }

        StartScan();
    }

    internal void StopIndex()
    {
        PropertyChanged -= ResumeChanges;
        _watching = false;
        _scan?.Cancel();
        _scan = null;
        foreach (FileSystemWatcher watcher in _watchers.Keys)
        {
            watcher.Dispose();
        }

        _watchers.Clear();
        _changes.Clear();
        _treeChanged = false;
    }

    private void ResumeChanges(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(IsBusyInDrawer) && !IsBusyInDrawer && _changes.Count > 0)
        {
            Dispatcher.UIThread.Post(ApplyChanges, DispatcherPriority.Background);
        }
    }

    private void HandleSourceRename(object sender, RenamedEventArgs args)
    {
        QueueChange(sender, args.OldFullPath, true);
        QueueChange(sender, args.FullPath, true);
    }

    private void HandleSourceChange(object sender, FileSystemEventArgs args)
    {
        QueueChange(sender, args.FullPath, args.ChangeType != WatcherChangeTypes.Changed);
    }

    private void HandleSourceError(object sender, ErrorEventArgs args)
    {
        Dispatcher.UIThread.Post(RefreshAfterError);

        void RefreshAfterError()
        {
            if (_watching)
            {
                Exception error = args.GetException();
                Status = "Refreshing Content: " + error.Message;
                Refresh();
            }
        }
    }

    private void QueueChange(object sender, string fullPath, bool structural)
    {
        FileSystemWatcher watcher = (FileSystemWatcher)sender;
        string relative = Path.GetRelativePath(watcher.Path, fullPath);
        string local = relative.Replace('\\', '/');
        if (local.StartsWith('.') || local.Contains("/.", StringComparison.Ordinal))
        {
            return;
        }

        bool directory = Directory.Exists(fullPath);
        if (directory && !structural)
        {
            return;
        }

        Dispatcher.UIThread.Post(InvalidateFolder);
        void InvalidateFolder()
        {
            if (!_watchers.TryGetValue(watcher, out AssetCatalog? catalog))
            {
                return;
            }

            if (catalog.IsCode && (local.StartsWith("bin/") || local.StartsWith("obj/") ||
                local.Contains("/bin/") || local.Contains("/obj/")))
            {
                return;
            }

            string path = Combine(catalog.Prefix, local);
            if (_changes.Count == 0)
            {
                Dispatcher.UIThread.Post(ApplyChanges, DispatcherPriority.Background);
            }

            if (directory || (structural && _folders.ContainsKey(path)))
            {
                _treeChanged = true;
                _changes.Add(path);
                string prefix = path + "/";
                foreach (string cached in _folders.Keys)
                {
                    if (cached.StartsWith(prefix, ContentManager.PathComparison))
                    {
                        _changes.Add(cached);
                    }
                }
            }

            string folder = GetFolder(path);
            _changes.Add(folder);
        }
    }

    private void ApplyChanges()
    {
        if (!_watching || IsBusyInDrawer || _changes.Count == 0)
        {
            return;
        }

        foreach (string folder in _changes)
        {
            _folders.Remove(folder);
        }

        _changes.Clear();
        StartScan();
    }

    private void StartScan()
    {
        if (!_watching)
        {
            return;
        }

        _scan?.Cancel();
        _scan = new CancellationTokenSource();
        Scan(_scan);
    }

    private async void Scan(CancellationTokenSource scan)
    {
        IReadOnlyList<AssetFolder> roots = Folders;
        bool treeChanged = _treeChanged;
        Dictionary<string, IReadOnlyList<AssetEntry>> fresh = new Dictionary<string, IReadOnlyList<AssetEntry>>(_folders, ContentManager.PathComparer);
        CancellationToken token = scan.Token;
        try
        {
            await Task.Run(ReadMissing, token);
            if (_scan != scan)
            {
                return;
            }

            foreach (KeyValuePair<string, IReadOnlyList<AssetEntry>> pair in fresh)
            {
                _folders.TryAdd(pair.Key, pair.Value);
            }

            if (treeChanged)
            {
                _treeChanged = false;
                ShowFolders(roots);
            }
            else
            {
                FindAssets();
            }

            IndexChanged?.Invoke();
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // A newer folder tree superseded this scan.
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            if (_scan == scan)
            {
                Status = "Could not index Content: " + error.Message;
            }
        }
        finally
        {
            if (_scan == scan)
            {
                _scan = null;
            }

            scan.Dispose();
        }

        void ReadMissing()
        {
            if (treeChanged)
            {
                roots = LoadFolders();
            }

            foreach (AssetFolder root in roots)
            {
                ReadTree(root, fresh, token);
            }
        }
    }

    private void ReadTree(AssetFolder folder, Dictionary<string, IReadOnlyList<AssetEntry>> target, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!target.ContainsKey(folder.Path))
        {
            AssetCatalog catalog = FindCatalog(folder.Path);
            target[folder.Path] = catalog.Find(folder.Path, false, type: null, "");
        }

        foreach (AssetFolder child in folder.Children)
        {
            ReadTree(child, target, token);
        }
    }

    private void Collect(AssetFolder folder, bool recursive, IReadOnlyList<AssetType> types, string text, List<AssetEntry> results, bool matchPath = false)
    {
        if (!_folders.TryGetValue(folder.Path, out IReadOnlyList<AssetEntry>? entries) && (!recursive || !_watching))
        {
            AssetCatalog catalog = FindCatalog(folder.Path);
            entries = catalog.Find(folder.Path, false, type: null, "");
            _folders.Add(folder.Path, entries);
        }

        if (entries is not null)
        {
            foreach (AssetEntry entry in entries)
            {
                if (AssetCatalog.Matches(entry, types, text, matchPath))
                {
                    results.Add(entry);
                    continue;
                }

                foreach (AssetEntry child in entry.Owned)
                {
                    if (AssetCatalog.Matches(child, types, text, matchPath))
                    {
                        results.Add(child);
                    }
                }
            }
        }

        if (recursive)
        {
            foreach (AssetFolder child in folder.Children)
            {
                Collect(child, true, types, text, results, matchPath);
            }
        }
    }

    private static int ComparePaths(AssetEntry first, AssetEntry second)
    {
        return StringComparer.OrdinalIgnoreCase.Compare(first.Path, second.Path);
    }

    private void ReloadFiles(string folder)
    {
        AssetCatalog catalog = FindCatalog(folder);
        _folders[folder] = catalog.Find(folder, false, type: null, "");
        FindAssets();
        IndexChanged?.Invoke();
    }
}
