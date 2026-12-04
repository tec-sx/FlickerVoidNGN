using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Engine.Animation.BlendSpaces;
using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Runtime.Content;

namespace FlickerVoid.Editor.Assets.Characters;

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
            AddFolder(items, root, Clips, 0);
        }

        string? chosen = Selected?.Path;
        Items = items;
        Selected = items.FirstOrDefault(item => item.Path == chosen);
    }

    private static void AddFolder(List<CharacterExplorerItem> items, string fullPath, string path, int depth)
    {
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
            items.Add(new CharacterExplorerItem(name, inner, IsFolder: true, depth, "Folder", ""));
            AddFolder(items, folder, inner, depth + 1);
        }

        string[] files = Directory.GetFiles(fullPath);
        Array.Sort(files, StringComparer.OrdinalIgnoreCase);
        foreach (string file in files)
        {
            string name = Path.GetFileName(file);
            string inner = path + "/" + name;
            if (name.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new CharacterExplorerItem(Path.GetFileNameWithoutExtension(name), inner, IsFolder: false, depth, "Film", ""));
            }
            else if (name.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
            {
                items.Add(new CharacterExplorerItem(Path.GetFileNameWithoutExtension(name), inner, IsFolder: false, depth, "Grid", ""));
            }
        }
    }
}
