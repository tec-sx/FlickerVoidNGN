using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Lists;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using FlickerVoid.Tools.Builder.Formats;
using Straylight.Framework.Gameplay.Animation.Clips;
using Straylight.Editor.Assets;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// The shared clip picker (board 5): the character's clips and blend spaces by name, a pill per folder of its clips folder with how
/// many it holds, and a search; each row shows whether it loops and its length, or how many clips a blend space blends.
/// </summary>
public sealed partial class ClipPickerViewModel : ObservableObject
{
    private const string All = "All";

    private readonly IContentManager _content;
    private readonly string _folder;
    private List<(ClipPickerRow Row, string Folder)> _all = [];

    public ClipPickerViewModel(IContentManager content, string folder)
    {
        _content = content;
        _folder = folder;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<FilterPill> Pills { get; private set; } = [];

    [ObservableProperty]
    public partial FilterPill? Pill { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<ClipPickerRow> Rows { get; private set; } = [];

    /// <summary>Whether the clip under the pointer plays on the character while the picker is open.</summary>
    [ObservableProperty]
    public partial bool Preview { get; set; } = true;

    /// <summary>The row under the pointer, which plays on the character while <see cref="Preview"/> is on.</summary>
    [ObservableProperty]
    public partial ClipPickerRow? Hovered { get; set; }

    /// <summary>Lists the clips folder again, keeping the pill chosen where it still is.</summary>
    public void Refresh()
    {
        List<(ClipPickerRow Row, string Folder)> all = [];
        string root = _content.GetFullPath(_folder);
        if (Directory.Exists(root))
        {
            foreach (string file in Directory.GetFiles(root, "*", SearchOption.AllDirectories))
            {
                bool isClip = file.EndsWith(ClipFile.Extension, StringComparison.OrdinalIgnoreCase);
                bool isBlend = file.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase);
                if (!isClip && !isBlend)
                {
                    continue;
                }

                string relative = Path.GetRelativePath(root, file).Replace('\\', '/');
                string path = _folder + "/" + relative;
                int slash = relative.IndexOf('/', StringComparison.Ordinal);
                string folder = slash < 0 ? "" : relative[..slash];
                ClipSummary summary = ClipSummary.Read(_content, path);
                string name = Path.GetFileNameWithoutExtension(file);
                all.Add((new ClipPickerRow(name, path, isBlend, summary.IsLoop, summary.Detail), folder));
            }
        }

        all.Sort(static (first, second) => string.Compare(first.Row.Name, second.Row.Name, StringComparison.OrdinalIgnoreCase));
        _all = all;
        List<FilterPill> pills = [new FilterPill(All, all.Count)];
        foreach (IGrouping<string, (ClipPickerRow Row, string Folder)> group in all.Where(static item => item.Folder.Length > 0).GroupBy(static item => item.Folder).OrderBy(static group => group.Key, StringComparer.OrdinalIgnoreCase))
        {
            pills.Add(new FilterPill(group.Key, group.Count(), group.Key));
        }

        string? chosen = Pill?.Name;
        Pills = pills;
        Pill = pills.FirstOrDefault(pill => pill.Name == chosen) ?? pills[0];
        Narrow();
    }

    /// <summary>Opens the picker afresh: every clip, no search.</summary>
    public void Reset()
    {
        Search = "";
        Pill = Pills.FirstOrDefault();
        Hovered = null;
    }

    partial void OnPillChanged(FilterPill? value) => Narrow();

    partial void OnSearchChanged(string value) => Narrow();

    private void Narrow()
    {
        string? folder = Pill?.Key as string;
        List<ClipPickerRow> rows = [];
        foreach ((ClipPickerRow row, string inFolder) in _all)
        {
            bool shown = folder is null || inFolder == folder;
            if (shown && row.Name.Contains(Search, StringComparison.OrdinalIgnoreCase))
            {
                rows.Add(row);
            }
        }

        Rows = rows;
    }
}
