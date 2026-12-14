using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Tags;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>
/// The Live dock's list of what the open level asks the music for: each tag its music areas and scripts ask for, who asks, and the
/// cue, layer or shot of the arrangement it brings in; a click asks for it in the preview. Without a level it lists the project's
/// music tags to ask for by hand. A tag the project does not have is listed with a warning, as it was probably renamed.
/// </summary>
public sealed partial class LiveAsks : ObservableObject
{
    public const string MusicTags = "Music";

    private readonly MusicArrangement _arrangement;
    private readonly TagCatalog _tags;
    private readonly Action<Tag, bool> _ask;
    private readonly HashSet<string> _asked = new(StringComparer.OrdinalIgnoreCase);

    public LiveAsks(MusicArrangement arrangement, TagCatalog tags, Action<Tag, bool> ask)
    {
        _arrangement = arrangement;
        _tags = tags;
        _ask = ask;
    }

    public ObservableCollection<LiveAskViewModel> Rows { get; } = [];

    [ObservableProperty]
    public partial bool HasLevel { get; private set; }

    [ObservableProperty]
    public partial string Note { get; private set; } = string.Empty;

    /// <summary>Reads the asks again: of the level named (null when none is open), its areas and the project's scripts.</summary>
    public void Refresh(string? level, IReadOnlyList<MusicAreaAsks> areas, IReadOnlyList<MusicScriptAsks> scripts)
    {
        HasLevel = level is not null;
        Rows.Clear();
        if (level is null)
        {
            Note = "No level is open: ask for the music's tags by hand.";
            foreach (string tag in FindMusicTags())
            {
                Rows.Add(MakeRow(tag, string.Empty));
            }

            return;
        }

        Note = $"What the level {level} asks for. Click a tag to ask for it here.";
        List<(string Tag, List<string> Who)> found = [];
        foreach (MusicAreaAsks area in areas)
        {
            foreach (string tag in area.Asks)
            {
                AddAsker(found, tag, area.Name);
            }
        }

        foreach (MusicScriptAsks script in scripts)
        {
            foreach (string tag in script.Asks)
            {
                AddAsker(found, tag, $"script {script.Name}");
            }
        }

        foreach ((string tag, List<string> who) in found)
        {
            string askers = string.Join(", ", who);
            Rows.Add(MakeRow(tag, askers));
        }
    }

    /// <summary>Asks for a row's tag in the preview, or lets it go when it is asked for.</summary>
    [RelayCommand]
    public void Toggle(LiveAskViewModel row) => Ask(row.Tag, !row.IsAsked);

    /// <summary>Asks for a tag in the preview, or lets it go, marking its row as the dock's click does.</summary>
    public void Ask(string tag, bool on)
    {
        if (on)
        {
            _asked.Add(tag);
        }
        else
        {
            _asked.Remove(tag);
        }

        foreach (LiveAskViewModel row in Rows.Where(row => string.Equals(row.Tag, tag, StringComparison.OrdinalIgnoreCase)))
        {
            row.IsAsked = on;
        }

        _ask(new Tag(tag), on);
    }

    private static void AddAsker(List<(string Tag, List<string> Who)> found, string tag, string who)
    {
        int index = found.FindIndex(each => string.Equals(each.Tag, tag, StringComparison.OrdinalIgnoreCase));
        if (index < 0)
        {
            found.Add((tag, [who]));
            return;
        }

        if (!found[index].Who.Contains(who))
        {
            found[index].Who.Add(who);
        }
    }

    private LiveAskViewModel MakeRow(string tag, string who)
    {
        string brings = DescribeBrings(new Tag(tag));
        bool warning = brings.Length == 0 && !_tags.Contains(tag);
        if (warning)
        {
            brings = "not a tag of the project: renamed?";
        }
        else if (brings.Length == 0)
        {
            brings = "nothing in this arrangement";
        }

        return new LiveAskViewModel(tag, who, brings, warning) { IsAsked = _asked.Contains(tag) };
    }

    /// <summary>The cues, layers and shots of the arrangement a tag brings in, as "cue Inn, layer Drums"; empty for none.</summary>
    private string DescribeBrings(Tag tag)
    {
        List<string> brings = [];
        brings.AddRange(_arrangement.Cues.Where(cue => cue.IsAskedBy(tag)).Select(cue => $"cue {cue.Name}"));
        brings.AddRange(_arrangement.Layers.Where(layer => layer.IsAskedBy(tag)).Select(layer => $"layer {layer.Name}"));
        brings.AddRange(_arrangement.Shots.Where(shot => shot.Triggers.Any(trigger => tag.MatchesTag(trigger))).Select(shot => $"shot {shot.Name}"));
        return string.Join(", ", brings);
    }

    /// <summary>The project's tags under Music with none under them, and every tag the arrangement's cues, layers and shots carry, in order.</summary>
    private List<string> FindMusicTags()
    {
        SortedSet<string> tags = new(StringComparer.Ordinal);
        IReadOnlyCollection<string> names = _tags.Names;
        foreach (string name in names.Where(name => name.StartsWith(MusicTags + ".", StringComparison.Ordinal)))
        {
            // A tag with tags under it groups them; the ones under it are what areas ask for.
            bool parent = names.Any(other => other.StartsWith(name + ".", StringComparison.Ordinal));
            if (!parent)
            {
                tags.Add(name);
            }
        }

        IEnumerable<Tag> carried = _arrangement.Cues.SelectMany(cue => cue.Triggers)
            .Concat(_arrangement.Layers.SelectMany(layer => layer.Triggers))
            .Concat(_arrangement.Shots.SelectMany(shot => shot.Triggers));
        foreach (Tag tag in carried)
        {
            tags.Add(tag.Name);
        }

        return [.. tags];
    }
}
