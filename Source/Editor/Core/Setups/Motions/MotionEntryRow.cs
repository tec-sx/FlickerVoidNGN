using Straylight.Editor.Core.Setups.Files;
using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Framework.Gameplay.Animation.Logic;

namespace Straylight.Editor.Core.Setups.Motions;

/// <summary>A line of the motion map's table (board 13): an entry of a motion, in the map it is from, and how the preview's tags take it.</summary>
public sealed partial class MotionEntryRow(string motion, MotionEntry entry, string map, string plays, string kind) : ObservableObject
{
    public string Motion { get; } = motion;

    public MotionEntry Entry { get; } = entry;

    /// <summary>The content path of the map the entry is in.</summary>
    public string Map { get; } = map;

    public string From => Path.GetFileName(Map);

    public string Name => Entry.Name;

    public IReadOnlyList<string> Tags => [.. Entry.Tags.Select(static tag => SetupTags.Name(tag))];

    /// <summary>Whether the entry is for no tags, its motion's default.</summary>
    public bool IsDefault => Entry.Tags.Count == 0;

    /// <summary>What it plays: a file by its path from the setup's folder, or a timeline under <c>Timelines/</c>.</summary>
    public string Plays { get; } = plays;

    /// <summary>Clip, Blend space, Take or Timeline.</summary>
    public string Kind { get; } = kind;

    /// <summary>Whether the preview's tags pick the entry, when the winners are marked.</summary>
    [ObservableProperty]
    public partial bool IsWinner { get; set; }

    /// <summary>Whether the preview holds all the entry's tags, so it could play.</summary>
    [ObservableProperty]
    public partial bool IsCandidate { get; set; } = true;

    [ObservableProperty]
    public partial bool IsSelected { get; set; }

    /// <summary>The entry's tags as the table draws them, each lit when the preview holds it.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<MotionTagChip> Chips { get; set; } = [];
}
