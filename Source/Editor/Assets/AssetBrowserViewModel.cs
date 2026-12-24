using System.Diagnostics.CodeAnalysis;
using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Menus;

namespace Straylight.Editor.Assets;

/// <summary>
/// The asset browser: the content folder's tree, the files of the selected folder, and a type filter and search that look
/// through everything below it. Opening a file raises <see cref="Opened"/>, which the editor answers by type. It creates,
/// renames and deletes files and folders through the content manager, so their source files follow in a development build.
/// Given the project's code folder, it shows it as a second root, Code, where it only writes new flow node classes.
/// </summary>
public sealed partial class AssetBrowserViewModel : ObservableObject
{
    private readonly ImportSources _imports;
    private readonly IContentManager _content;
    private readonly UnsavedContent? _edits;
    private readonly List<AssetCatalog> _catalogs;
    private readonly AssetCatalog? _code;
    private readonly HashSet<string> _expanded = [];
    private readonly Stack<string> _back = new();
    private bool _goingBack;

    /// <summary>Browses the content; <paramref name="codeFolder"/> is the project's source folder, shown as Code.</summary>
    public AssetBrowserViewModel(IContentManager content, string? codeFolder = null)
    {
        _content = content;
        _edits = content as UnsavedContent;
        _imports = new ImportSources(content);
        ListNewChoices();
        ImportChoices = ListImports();
        Build = new ContentBuildViewModel(content);
        Build.PropertyChanged += HandleBuildChanged;
        _catalogs = AssetCatalog.ForContent(content);
        if (codeFolder is not null)
        {
            _code = AssetCatalog.ForCode(codeFolder);
            _catalogs.Add(_code);
        }

        Filters = AssetTypes.Filters;
        SelectedFilter = Filters[0];
        Refresh();
    }

    /// <summary>Lists what <see cref="NewChoices"/> creates: a folder and each asset type New makes.</summary>
    [MemberNotNull(nameof(NewChoices))]
    private void ListNewChoices()
    {
        List<MenuChoice> choices = [new("Folder", CreateFolder, Icon: "NewFolder")];
        foreach (AssetType type in AssetTypes.Files)
        {
            if (type.New is { } made)
            {
                Action create = () => Create(type);
                if (type == AssetTypes.Character)
                {
                    create = OpenNewCharacter;
                }
                else if (type.OpensNew)
                {
                    create = () => AskName(type);
                }

                choices.Add(new MenuChoice(made.Label, create, made.Group, type.Icon));
            }
        }

        NewChoices = choices;
    }

    /// <summary>Raised when a file is opened, by double-click or Enter.</summary>
    public event Action<AssetEntry>? Opened;

    /// <summary>
    /// Raised by New for a type whose file opens at once in its creator: the view asks its name first, as the colours made with it
    /// are named after it, and calls <see cref="Create(AssetType, string?)"/>.
    /// </summary>
    public event Action<AssetType>? NameAsked;

    public event Action? Dropped;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsBusyInDrawer))]
    internal partial bool IsInteracting { get; set; }

    public bool IsBusyInDrawer
    {
        get { return IsInteracting || ModelImport is not null || NewCharacter is not null; }
    }

    internal void EndDrag(bool dropped)
    {
        IsInteracting = false;
        if (dropped)
        {
            Dropped?.Invoke();
        }
    }

    public string? OpenScene { get; set; }

    /// <summary>Raised with a file's path to show what it names and what names it.</summary>
    public event Action<string>? ReferencesRequested;

    public IReadOnlyList<AssetFilter> Filters { get; }

    /// <summary>
    /// What the browser can create in the selected folder, in groups: folders and scenes, then materials and moods, flows, a data
    /// asset of each registered type and a table of each row type. Each menu showing them picks how to group them.
    /// </summary>
    [ObservableProperty]
    public partial IReadOnlyList<MenuChoice> NewChoices { get; private set; }

    /// <summary>The roots of the tree: the game's source folders in a development build, else the content folder.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<AssetFolder> Folders { get; set; } = [];

    [ObservableProperty]
    public partial AssetFolder? SelectedFolder { get; set; }

    [ObservableProperty]
    public partial AssetFilter SelectedFilter { get; set; }

    /// <summary>The breadcrumb's start: the folders above the selected one, each followed by a slash (Content / Art / ).</summary>
    public string FolderTrail
    {
        get
        {
            if (SelectedFolder is null || Folders.Count == 0)
            {
                return "";
            }

            IReadOnlyList<AssetFolder> ancestors = FindAncestors(SelectedFolder);
            return string.Concat(ancestors.Select(static folder => $"{folder.Name} / "));
        }
    }

    /// <summary>The breadcrumb's end: the selected folder's name.</summary>
    public string FolderName => SelectedFolder?.Name ?? "";

    /// <summary>What the search box says it searches.</summary>
    public string SearchHint => $"Search in {FolderName}";

    [ObservableProperty]
    public partial string SearchText { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<AssetEntry> Assets { get; set; } = [];

    /// <summary>What the browser shows: the selected folder's subfolders, then <see cref="Assets"/>; only the files while searching or filtering.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<AssetEntry> Items { get; set; } = [];

    /// <summary>The file or folder item renaming, deleting and moving work on; with none, renaming works on the selected folder.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanReimport))]
    public partial AssetEntry? SelectedAsset { get; set; }

    /// <summary>Why the last file operation was refused, or what it did when that isn't plain to see; else empty.</summary>
    [ObservableProperty]
    public partial string Status { get; set; } = "";

    /// <summary>Reads the folders and files again, keeping the selected folder when it still exists.</summary>
    [RelayCommand]
    public void Refresh()
    {
        _folders.Clear();
        IReadOnlyList<AssetFolder> roots = LoadFolders();
        ShowFolders(roots);
        StartScan();
    }

    private List<AssetFolder> LoadFolders()
    {
        List<AssetFolder> roots = new List<AssetFolder>();
        foreach (AssetCatalog catalog in _catalogs)
        {
            AssetFolder root = catalog.GetFolders();
            roots.Add(root);
        }

        return roots;
    }

    private void ShowFolders(IReadOnlyList<AssetFolder> roots)
    {
        string? selected = SelectedFolder?.Path;
        Folders = roots;
        SelectFolder(selected ?? roots[0].Path);
    }

    /// <summary>Every file of every catalog, for searches outside the browser (the command palette).</summary>
    public IReadOnlyList<AssetEntry> FindFiles(string search = "")
    {
        List<AssetEntry> files = new List<AssetEntry>();
        string query = search.Replace('\\', '/');
        foreach (AssetFolder root in Folders)
        {
            Collect(root, true, Array.Empty<AssetType>(), query, files, matchPath: true);
        }

        files.Sort(ComparePaths);
        return files;
    }

    [RelayCommand]
    public void Open(AssetEntry? asset)
    {
        if (asset is null)
        {
            return;
        }

        if (asset.Type == AssetTypes.Folder)
        {
            SelectFolder(asset.Path);
            return;
        }

        Opened?.Invoke(asset);
    }

    /// <summary>Asks for the references of the file, or of the selected one (Alt+Shift+R); a folder has none.</summary>
    [RelayCommand]
    public void ShowReferences(AssetEntry? asset)
    {
        AssetEntry? shown = asset ?? SelectedAsset;
        if (shown is null || shown.Type == AssetTypes.Folder)
        {
            return;
        }

        ReferencesRequested?.Invoke(shown.Path);
    }

    /// <summary>Shows the file's folder with the file selected, as Unreal's Browse to Asset does; null when there is no such file.</summary>
    public AssetEntry? Reveal(string path)
    {
        string folder = GetFolder(path);
        SelectedFilter = Filters[0];
        SearchText = "";
        ReloadFiles(folder);
        SelectFolder(folder);
        AssetEntry? owner = Assets.FirstOrDefault(asset => asset.Owned.Any(owned => owned.Path == path));
        if (owner is not null && _expanded.Add(owner.Path))
        {
            FindAssets();
        }

        AssetEntry? found = Items.FirstOrDefault(item => item.Path == path);
        if (found is not null)
        {
            SelectedAsset = found;
        }

        return found;
    }

    /// <summary>Shows the selected folder's parent; the roots stay where they are.</summary>
    [RelayCommand(CanExecute = nameof(CanGoUp))]
    public void Up()
    {
        if (SelectedFolder is not { } folder || Folders.Contains(folder))
        {
            return;
        }

        string parent = GetFolder(folder.Path);
        SelectFolder(parent);
    }

    public bool CanGoUp => SelectedFolder is { } folder && !Folders.Contains(folder);

    /// <summary>Shows the folder shown before this one, as a browser's Back does.</summary>
    [RelayCommand(CanExecute = nameof(CanGoBack))]
    public void Back()
    {
        if (!_back.TryPop(out string? path))
        {
            return;
        }

        _goingBack = true;
        SelectFolder(path);
        _goingBack = false;
        BackCommand.NotifyCanExecuteChanged();
    }

    public bool CanGoBack => _back.Count > 0;

    /// <summary>The folders above the folder, from its root down to its parent, which the tree opens to show it.</summary>
    public IReadOnlyList<AssetFolder> FindAncestors(AssetFolder folder)
    {
        List<AssetFolder> ancestors = [];
        CollectAncestors(Folders, folder, ancestors);
        return ancestors;
    }

    /// <summary>Lists a group's owned files after it, or folds them away again.</summary>
    [RelayCommand]
    public void ToggleExpanded(AssetEntry entry)
    {
        if (!_expanded.Remove(entry.Path))
        {
            _expanded.Add(entry.Path);
        }

        FindAssets();
    }

    /// <summary>
    /// Moves a file or folder into a folder, keeping its name, and a file of a group with the whole group; a folder never goes
    /// into itself or below it.
    /// </summary>
    public void MoveTo(AssetEntry item, string folder)
    {
        Status = "";
        if (RefuseCode(item.Path) || RefuseCode(folder) || RefuseWhileImporting())
        {
            return;
        }

        bool intoItself = ContentManager.PathComparer.Equals(folder, item.Path) || folder.StartsWith(item.Path + "/", ContentManager.PathComparison);
        if (item.Type == AssetTypes.Folder && intoItself)
        {
            Status = $"{item.Name} can't go into itself.";
            return;
        }

        AssetEntry group = GetGroup(item);
        if (GetFolder(group.Path) == folder)
        {
            return;
        }

        if (MoveGroup(group, folder, group.Name, copy: false) is not null)
        {
            SelectedAsset = null;
            Refresh();
        }
    }

    [RelayCommand]
    public void CreateFolder()
    {
        Status = "";
        if (RefuseCode(SelectedFolder?.Path))
        {
            return;
        }

        string path = FindFreePath("New Folder", "");
        _content.CreateFolder(path);
        Refresh();
        SelectFolder(path);
    }

    /// <summary>Creates a file of the type, as its <see cref="AssetType.New"/> writes one, in the selected folder and selects it.</summary>
    public void Create(AssetType type)
    {
        AssetNew made = type.New ?? throw new ArgumentException($"New makes no {type.Name} files.", nameof(type));
        Create(type, made.FileName);
    }

    /// <summary>Creates a file of the type under the name, numbered while it is taken.</summary>
    public void Create(AssetType type, string? name)
    {
        AssetNew made = type.New ?? throw new ArgumentException($"New makes no {type.Name} files.", nameof(type));
        Status = "";
        if (RefuseName(name))
        {
            return;
        }

        bool isMade = CreateFile(name.Trim(), type.Extensions[0], made.Schema, made.Write);
        if (isMade && type.OpensNew && SelectedAsset is not null)
        {
            Open(SelectedAsset);
        }
    }

    /// <summary>The name New gives a file of the type in the selected folder when nobody gives another.</summary>
    public string FindNewName(AssetType type)
    {
        AssetNew made = type.New ?? throw new ArgumentException($"New makes no {type.Name} files.", nameof(type));
        string extension = type.Extensions[0];
        string path = FindFreePath(made.FileName, extension);
        string file = Path.GetFileName(path);
        return file.Substring(0, file.Length - extension.Length);
    }

    private void AskName(AssetType type)
    {
        Status = "";
        if (RefuseCode(SelectedFolder?.Path))
        {
            return;
        }

        if (NameAsked is null)
        {
            Create(type);
        }
        else
        {
            NameAsked.Invoke(type);
        }
    }

    /// <summary>Refuses what can't be a file's name.</summary>
    private bool RefuseName([NotNullWhen(false)] string? name)
    {
        if (!string.IsNullOrWhiteSpace(name) && name.IndexOfAny(['/', '\\']) < 0 && name.IndexOfAny(Path.GetInvalidFileNameChars()) < 0)
        {
            return false;
        }

        Status = $"'{name}' can't be a file name.";
        return true;
    }

    /// <summary>
    /// Renames the selected file, keeping its extensions, with the other files of its group, or the selected folder when no file
    /// is selected.
    /// </summary>
    [RelayCommand]
    public void Rename(string? name)
    {
        Status = "";
        string? path = SelectedAsset?.Path ?? SelectedFolder?.Path;
        if (RefuseCode(path) || RefuseWhileImporting())
        {
            return;
        }

        if (RefuseName(name))
        {
            return;
        }

        if (SelectedAsset is { } selected)
        {
            AssetEntry asset = GetGroup(selected);
            string assetFolder = GetFolder(asset.Path);
            if (MoveGroup(asset, assetFolder, name, copy: false) is { } newPath)
            {
                if (asset.Type == AssetTypes.Folder)
                {
                    Refresh();
                }

                ReloadFiles(assetFolder);
                SelectedAsset = Items.FirstOrDefault(entry => entry.Path == newPath);
            }

            return;
        }

        if (SelectedFolder is { Path.Length: > 0 } folder)
        {
            string newPath = Combine(GetFolder(folder.Path), name);
            if (CanMove(folder.Path, newPath, false) && Move(folder.Path, newPath))
            {
                Refresh();
                SelectFolder(newPath);
            }
        }
    }

    /// <summary>Deletes a file another editor names, forgetting where it was imported from, and lists the folder again.</summary>
    public void DeleteFile(string path)
    {
        _content.Delete(path);
        _imports.Remove(path);
        if (SelectedAsset?.Path == path)
        {
            SelectedAsset = null;
        }

        string parent = GetFolder(path);
        ReloadFiles(parent);
    }

    /// <summary>
    /// Deletes the selected file with the files it owns (an owned file goes alone), or the selected folder with everything in it
    /// when no file is selected.
    /// </summary>
    [RelayCommand]
    public void Delete()
    {
        Status = "";
        string? path = SelectedAsset?.Path ?? SelectedFolder?.Path;
        if (RefuseCode(path) || RefuseWhileImporting())
        {
            return;
        }

        if (SelectedAsset is { } asset)
        {
            AssetEntry target = asset.Owner is null ? GetGroup(asset) : asset;
            List<AssetEntry> files = target.GroupFiles;
            foreach (AssetEntry file in files)
            {
                if (!DeleteEntry(file.Path))
                {
                    return;
                }
            }

            SelectedAsset = null;
            if (asset.Type == AssetTypes.Folder)
            {
                Refresh();
            }

            string containingFolder = GetFolder(asset.Path);
            ReloadFiles(containingFolder);
            return;
        }

        if (SelectedFolder is { Path.Length: > 0 } folder)
        {
            string parent = GetFolder(folder.Path);
            if (DeleteEntry(folder.Path))
            {
                Refresh();
                SelectFolder(parent);
            }
        }
    }

    private bool DeleteEntry(string path)
    {
        try
        {
            _content.Delete(path);
            _imports.Remove(path);
            return true;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Refresh();
            Status = "Delete stopped at " + path + ". Check the remaining files: " + exception.Message;
            return false;
        }
    }

    /// <summary>Copies the selected file with the other files of its group under the first free numbered name, and selects the copy.</summary>
    [RelayCommand]
    public void Duplicate()
    {
        Status = "";
        if (SelectedAsset is not { } selected || RefuseCode(selected.Path))
        {
            return;
        }

        if (selected.Type == AssetTypes.Folder)
        {
            Status = "Only files are duplicated.";
            return;
        }

        AssetEntry asset = GetGroup(selected);
        string folder = GetFolder(asset.Path);
        string name = FindFreeName(asset, folder);
        string? copy = MoveGroup(asset, folder, name, copy: true);
        ReloadFiles(folder);
        SelectedAsset = Items.FirstOrDefault(entry => entry.Path == copy);
    }

    /// <summary>The full path of a content file's source, which is the content folder's own file without a build.</summary>
    public string GetSourcePath(string path)
    {
        AssetCatalog catalog = FindCatalog(path);
        return catalog.GetFullPath(path);
    }

    /// <summary>The full path of a file or folder the browser shows, in the content or the code.</summary>
    public string GetFullPath(AssetEntry entry)
    {
        AssetCatalog catalog = FindCatalog(entry.Path);
        if (catalog.IsCode)
        {
            return catalog.GetFullPath(entry.Path);
        }

        return _content.GetFullPath(entry.Path);
    }

    partial void OnSelectedFolderChanged(AssetFolder? oldValue, AssetFolder? newValue)
    {
        if (!_goingBack && oldValue is not null && newValue is not null && oldValue.Path != newValue.Path)
        {
            _back.Push(oldValue.Path);
            BackCommand.NotifyCanExecuteChanged();
        }

        UpCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedFolderChanged(AssetFolder? value)
    {
        OnPropertyChanged(nameof(FolderTrail));
        OnPropertyChanged(nameof(FolderName));
        OnPropertyChanged(nameof(SearchHint));
        FindAssets();
    }

    partial void OnSelectedFilterChanged(AssetFilter value) => FindAssets();

    partial void OnSearchTextChanged(string value) => FindAssets();

    /// <summary>Fills <paramref name="names"/> with the folders from a root down to the one above <paramref name="wanted"/>.</summary>
    private static bool CollectAncestors(IReadOnlyList<AssetFolder> folders, AssetFolder wanted, List<AssetFolder> ancestors)
    {
        foreach (AssetFolder folder in folders)
        {
            if (folder == wanted)
            {
                return true;
            }

            ancestors.Add(folder);
            if (CollectAncestors(folder.Children, wanted, ancestors))
            {
                return true;
            }

            ancestors.RemoveAt(ancestors.Count - 1);
        }

        return false;
    }

    private void FindAssets()
    {
        if (Folders.Count == 0)
        {
            return;
        }

        AssetFolder folder = SelectedFolder ?? Folders[0];
        IReadOnlyList<AssetType> types = SelectedFilter?.Types ?? [];
        string text = SearchText ?? "";
        bool recursive = types.Count > 0 || text.Length > 0;
        List<AssetEntry> found = new List<AssetEntry>();
        Collect(folder, recursive, types, text, found);
        if (recursive)
        {
            found.Sort(ComparePaths);
        }

        Assets = MarkImporting(found);
        List<AssetEntry> items = [];
        if (!recursive && SelectedFolder is not null)
        {
            foreach (AssetFolder child in SelectedFolder.Children)
            {
                items.Add(new AssetEntry(child.Path, child.Name, AssetTypes.Folder));
            }
        }

        foreach (AssetEntry asset in Assets)
        {
            if (asset.Owned.Count == 0 || !_expanded.Contains(asset.Path))
            {
                items.Add(asset);
                continue;
            }

            items.Add(asset with { IsExpanded = true });
            items.AddRange(asset.Owned);
        }

        if (SameItems(items))
        {
            return;
        }

        AssetEntry? selected = SelectedAsset;
        Items = items;
        if (selected is not null)
        {
            SelectedAsset = null;
            foreach (AssetEntry entry in items)
            {
                if (ContentManager.PathComparer.Equals(selected.Path, entry.Path))
                {
                    SelectedAsset = entry;
                    break;
                }
            }
        }
    }

    private bool SameItems(List<AssetEntry> items)
    {
        if (Items.Count != items.Count)
        {
            return false;
        }

        for (int i = 0; i < items.Count; i++)
        {
            AssetEntry next = items[i];
            AssetEntry current = Items[i];
            if (!ReferenceEquals(next, current) && (next.Type != AssetTypes.Folder || next != current))
            {
                return false;
            }
        }

        return true;
    }

    private bool CreateFile(string name, string extension, string schema, Func<string, string> write)
    {
        Status = "";
        string folder = SelectedFolder?.Path ?? "";
        if (RefuseCode(folder))
        {
            return false;
        }

        string path = FindFreePath(name, extension);
        AssetCatalog catalog = FindCatalog(folder);
        string schemaPath = catalog.GetSchemaPath(folder, schema);
        string contents = write(schemaPath);
        byte[] bytes = Encoding.UTF8.GetBytes(contents);
        _content.Write(path, bytes);
        SearchText = "";
        ReloadFiles(folder);
        SelectedAsset = Assets.FirstOrDefault(entry => entry.Path == path);
        return SelectedAsset is not null;
    }

    /// <summary>The name with the extension in the selected folder, numbered from 2 while it is taken.</summary>
    private string FindFreePath(string name, string extension)
    {
        string folder = SelectedFolder?.Path ?? "";
        return FindFreePath(folder, name, extension);
    }

    private string FindFreePath(string folder, string name, string extension)
    {
        string path = Combine(folder, name + extension);
        int number = 2;
        while (Exists(path))
        {
            path = Combine(folder, $"{name} {number}{extension}");
            number++;
        }

        return path;
    }

    /// <summary>Refuses an operation on code, which the content manager doesn't hold; code is edited in the IDE.</summary>
    private bool RefuseCode(string? path)
    {
        if (path is null || !FindCatalog(path).IsCode)
        {
            return false;
        }

        Status = "Edit code in your IDE: the browser only adds flow nodes to the code.";
        return true;
    }

    private bool CanMove(string path, string newPath, bool copy)
    {
        if (_edits is not null && ((!copy && _edits.HasEditsAt(path)) || _edits.HasEditsAt(newPath)))
        {
            Status = "Save or discard edits to " + path + " and its related files before moving to " + newPath + ".";
            return false;
        }

        if (!copy && OpenScene is not null)
        {
            string root = _content.GetFullPath(path);
            string scene = _content.GetFullPath(OpenScene);
            if (ContentManager.ContainsPath(root, scene))
            {
                Status = "Save or discard edits to " + OpenScene + " and open another scene before moving it.";
                return false;
            }
        }

        if (Exists(newPath))
        {
            Status = $"{newPath} already exists.";
            return false;
        }

        return true;
    }

    private bool Move(string path, string newPath)
    {
        try
        {
            _content.Move(path, newPath);
            _imports.Move(path, newPath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Refresh();
            Status = "Move stopped at " + path + " to " + newPath + ". Earlier files may have moved. " + exception.Message;
            return false;
        }

        return true;
    }

    /// <summary>The group a file is part of: its owner with the owned files, or the file itself when no file owns it.</summary>
    private AssetEntry GetGroup(AssetEntry entry)
    {
        if (entry.Type == AssetTypes.Folder)
        {
            return entry;
        }

        // A sidecar may have been saved since the drawer listed this group.
        string owner = entry.Owner ?? entry.Path;
        string folder = GetFolder(owner);
        AssetCatalog catalog = FindCatalog(folder);
        IReadOnlyList<AssetEntry> entries = catalog.Find(folder, recursive: false, type: null, text: "");
        foreach (AssetEntry found in entries)
        {
            if (ContentManager.PathComparer.Equals(found.Path, owner))
            {
                return found;
            }
        }

        return entry;
    }

    /// <summary>
    /// Moves or copies a group to the name in the folder, each file keeping what follows the group's name (Van.blend goes as
    /// Truck.blend with Van.slvehicle as Truck.slvehicle); refused, with nothing moved, when any new path is taken. Returns the
    /// group's new path.
    /// </summary>
    private string? MoveGroup(AssetEntry group, string folder, string name, bool copy)
    {
        List<AssetEntry> files = group.GroupFiles;
        List<string> newPaths = [];
        foreach (AssetEntry file in files)
        {
            string newPath = GetGroupPath(file, group, folder, name);
            if (!CanMove(file.Path, newPath, copy))
            {
                return null;
            }

            newPaths.Add(newPath);
        }

        for (int index = 0; index < files.Count; index++)
        {
            string path = files[index].Path;
            if (copy)
            {
                string sourcePath = GetSourcePath(path);
                byte[] bytes = File.ReadAllBytes(sourcePath);
                _content.Write(newPaths[index], bytes);
            }
            else if (!Move(path, newPaths[index]))
            {
                return null;
            }
        }

        if (!copy && _expanded.Remove(group.Path))
        {
            _expanded.Add(newPaths[0]);
        }

        return newPaths[0];
    }

    /// <summary>The group's name numbered from 2, the first that none of its files takes in the folder.</summary>
    private string FindFreeName(AssetEntry group, string folder)
    {
        List<AssetEntry> files = group.GroupFiles;
        int number = 2;
        while (true)
        {
            string name = $"{group.Name} {number}";
            bool taken = false;
            foreach (AssetEntry file in files)
            {
                string path = GetGroupPath(file, group, folder, name);
                taken |= Exists(path);
            }

            if (!taken)
            {
                return name;
            }

            number++;
        }
    }

    /// <summary>The path a file of the group has once the group is named <paramref name="name"/> in the folder.</summary>
    private static string GetGroupPath(AssetEntry file, AssetEntry group, string folder, string name)
    {
        string fileName = file.Path[(file.Path.LastIndexOf('/') + 1)..];
        string rest = fileName[group.Name.Length..];
        return Combine(folder, name + rest);
    }

    /// <summary>Whether the path is taken in the content or in its source, which holds files the build leaves out (Van.blend).</summary>
    private bool Exists(string path)
    {
        AssetEntry entry = new(path, "", AssetTypes.Other);
        string fullPath = GetFullPath(entry);
        string sourcePath = GetSourcePath(path);
        return File.Exists(fullPath) || Directory.Exists(fullPath) || File.Exists(sourcePath) || Directory.Exists(sourcePath);
    }

    private void SelectFolder(string path)
    {
        AssetFolder? found = null;
        foreach (AssetFolder root in Folders)
        {
            found ??= FindFolder(root, path);
        }

        AssetFolder next = found ?? Folders[0];
        if (SelectedFolder == next)
        {
            FindAssets();
        }
        else
        {
            SelectedFolder = next;
        }
    }

    /// <summary>The catalog whose root holds the content path, the one with the longest prefix when roots nest.</summary>
    private AssetCatalog FindCatalog(string path) => AssetCatalog.FindHolding(_catalogs, path);

    private static string GetFolder(string path)
    {
        int slash = path.LastIndexOf('/');
        if (slash < 0)
        {
            return "";
        }

        return path[..slash];
    }

    private static string Combine(string folder, string name)
    {
        if (folder.Length == 0)
        {
            return name;
        }

        return $"{folder}/{name}";
    }

    private static AssetFolder? FindFolder(AssetFolder folder, string path)
    {
        if (folder.Path == path)
        {
            return folder;
        }

        foreach (AssetFolder child in folder.Children)
        {
            AssetFolder? found = FindFolder(child, path);
            if (found is not null)
            {
                return found;
            }
        }

        return null;
    }
}
