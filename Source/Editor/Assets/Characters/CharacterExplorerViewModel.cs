using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Editor.Assets;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// The character's explorer in the outliner's place: its animations, the clips and blend spaces in its clips folder, folders
/// first and each folder's files under it.
/// </summary>
public sealed partial class CharacterExplorerViewModel : ObservableObject
{
    private readonly IContentManager _content;

    public CharacterExplorerViewModel(IContentManager content, string clips)
    {
        _content = content;
        Clips = clips;
        Refresh();
    }

    /// <summary>The folder the character's animations are in.</summary>
    public string Clips { get; }

    [ObservableProperty]
    public partial IReadOnlyList<CharacterExplorerItem> Items { get; private set; } = [];

    /// <summary>The text the names are filtered by; a folder stays while something in it matches.</summary>
    [ObservableProperty]
    public partial string Filter { get; set; } = "";

    /// <summary>The line chosen, which the viewport plays when it is a clip.</summary>
    [ObservableProperty]
    public partial CharacterExplorerItem? Selected { get; set; }

    /// <summary>Lists the folder again, keeping the line chosen where it still is.</summary>
    public void Refresh()
    {
        List<CharacterExplorerItem> items = [];
        string root = _content.GetFullPath(Clips);
        if (Directory.Exists(root))
        {
            AddFolder(items, root, Clips, 0, Filter);
        }

        string? chosen = Selected?.Path;
        Items = items;
        Selected = items.FirstOrDefault(item => item.Path == chosen);
    }

    partial void OnFilterChanged(string value) => Refresh();

    /// <summary>Adds the folder's folders and clips matching the filter, each clip with its length, and gives how many clips it added.</summary>
    private int AddFolder(List<CharacterExplorerItem> items, string fullPath, string path, int depth, string filter)
    {
        int count = 0;
        string[] folders = Directory.GetDirectories(fullPath);
        Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
        foreach (string folder in folders)
        {
            string name = Path.GetFileName(folder);
            if (name.StartsWith('.'))
            {
                continue;
            }

            string inner = path + "/" + name;
            int at = items.Count;
            int inside = AddFolder(items, folder, inner, depth + 1, filter);
            if (inside > 0 || filter.Length == 0)
            {
                items.Insert(at, new CharacterExplorerItem(name, inner, IsFolder: true, depth, "Folder", inside.ToString(CultureInfo.InvariantCulture)));
            }

            count += inside;
        }

        // Clips first, then blend spaces, then setups, each by name.
        string[] files = Directory.GetFiles(fullPath);
        Array.Sort(files, CompareFiles);
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            string inner = path + "/" + name;
            string shown = Path.GetFileNameWithoutExtension(name);
            if (!shown.Contains(filter, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            if (name.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                ClipSummary summary = ClipSummary.Read(_content, inner);
                items.Add(new CharacterExplorerItem(shown, inner, IsFolder: false, depth, AssetTypes.Clip.Icon, summary.Detail));
                count++;
            }
            else if (name.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                ClipSummary summary = ClipSummary.Read(_content, inner);
                items.Add(new CharacterExplorerItem(shown, inner, IsFolder: false, depth, AssetTypes.BlendSpace.Icon, summary.Detail));
                count++;
            }
            else if (name.EndsWith(PoseGraphFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new CharacterExplorerItem(shown, inner, IsFolder: false, depth, AssetTypes.AnimationSetup.Icon, ""));
                count++;
            }
        }

        return count;
    }

    private static int CompareFiles(string left, string right)
    {
        int leftKind = Rank(left);
        int rightKind = Rank(right);
        if (leftKind != rightKind)
        {
            return leftKind.CompareTo(rightKind);
        }

        return StringComparer.OrdinalIgnoreCase.Compare(left, right);
    }

    /// <summary>Where a file comes among its folder's: clips, then blend spaces, then setups.</summary>
    private static int Rank(string file)
    {
        if (file.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        return file.EndsWith(PoseGraphFile.Extension, StringComparison.OrdinalIgnoreCase) ? 2 : 0;
    }
}
