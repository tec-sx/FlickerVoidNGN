using System.Globalization;

using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Music.Arrangements;

/// <summary>
/// The list a clip's triangle opens: the sounds of its layer's group (its fills group when it has only that, every sound when it has neither), those that fit first, then
/// those repeated, then those cut, each with its length against the section's ("2 bars · twice", "8 bars · cut to 4") and a tick on
/// the one it plays. Picking one, or a turn of the wheel over the triangle, swaps that section of the loop only.
/// </summary>
public sealed class ClipChoicesViewModel
{
    private ClipPass _pass;
    private readonly ArrangementEdits _edits;

    public ClipChoicesViewModel(ClipPass pass, ArrangementTimeline timeline, SoundGroups groups, ArrangementEdits edits)
    {
        _pass = pass;
        _edits = edits;
        int index = timeline.Arrangement.Layers.IndexOf(pass.Layer);
        TintKey = ArrangementTimeline.LayerTint(Math.Max(index, 0));
        Tag group = pass.Layer.Group;
        bool fills = !group.IsValid && pass.Layer.FillGroup.IsValid;
        if (fills)
        {
            group = pass.Layer.FillGroup;
        }

        HasGroup = group.IsValid;
        List<ClipChoice> choices = [];
        foreach (string path in groups.SoundsIn(group))
        {
            if (IsSoundFile(path))
            {
                choices.Add(MakeChoice(path, timeline));
            }
        }

        choices.Sort(CompareChoices);
        Choices = choices;
        string unit = choices.Count == 1 ? "sound" : "sounds";
        if (!HasGroup)
        {
            Title = "All sounds";
            Note = $"no group on the layer · {choices.Count} {unit}";
            Hint = "Picking one swaps this section only. Set a group for the layer to list only its sounds.";
            return;
        }

        Title = SoundGroups.NameOf(group);
        string which = fills ? "the layer's fills group" : "the layer's group";
        Note = $"{which} · {choices.Count} {unit}";
        Hint = choices.Count == 1
            ? $"{Title} holds only this sound: add more to it in the Sounds list to swap between them."
            : "Picking one swaps this section only. The layer's group is set in the Layer tab; sounds join a group in the Sounds list.";
    }

    public bool HasGroup { get; }

    public string Title { get; }

    public string Note { get; } = string.Empty;

    public IReadOnlyList<ClipChoice> Choices { get; } = [];

    public string Hint { get; }

    public MusicLayer Layer => _pass.Layer;

    /// <summary>The theme colour's key of the clip's layer, which the waveforms are drawn in.</summary>
    public string TintKey { get; }

    public void Pick(ClipChoice choice)
    {
        if (string.Equals(choice.Path, _pass.Clip.Sound, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        MusicClip played = _edits.SwapSound(_pass, choice.Path);
        _pass = new ClipPass(_pass.Layer, played, 0, played.Bars);
    }

    /// <summary>Swaps to the sound after the one played (1) or before it (-1); nothing past either end.</summary>
    public void Step(int step)
    {
        int current = -1;
        for (int index = 0; index < Choices.Count; index++)
        {
            if (string.Equals(Choices[index].Path, _pass.Clip.Sound, StringComparison.OrdinalIgnoreCase))
            {
                current = index;
            }
        }

        int next = current + step;
        if (current < 0 || next < 0 || next >= Choices.Count)
        {
            return;
        }

        Pick(Choices[next]);
    }

    private static bool IsSoundFile(string path)
    {
        return path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
    }

    private ClipChoice MakeChoice(string path, ArrangementTimeline timeline)
    {
        string name = Path.GetFileNameWithoutExtension(path);
        bool current = string.Equals(path, _pass.Clip.Sound, StringComparison.OrdinalIgnoreCase);
        double? bars = timeline.MeasureBars(_pass.Layer, path);
        float[]? peaks = timeline.FindPeaks(path);
        if (bars is not { } found)
        {
            return new ClipChoice(path, name, peaks, "can't be read", current) { Fit = 3 };
        }

        double section = _pass.End - _pass.Start;
        string length = DescribeLength(found, section);
        int fit = 0;
        if (found > section + 1e-6)
        {
            fit = 2;
        }
        else if (found < section - 1e-6)
        {
            fit = 1;
        }

        return new ClipChoice(path, name, peaks, length, current) { IsCut = fit == 2, Fit = fit };
    }

    private static int CompareChoices(ClipChoice first, ClipChoice second)
    {
        int byFit = first.Fit.CompareTo(second.Fit);
        if (byFit != 0)
        {
            return byFit;
        }

        return string.Compare(first.Name, second.Name, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>A sound's bars, and how it fills a clip of other bars: repeated ("twice", "3 times") or cut.</summary>
    private static string DescribeLength(double bars, double clipBars)
    {
        string own = ArrangementTimeline.DescribeBars(bars);
        if (Math.Abs(bars - clipBars) < 1e-6)
        {
            return own;
        }

        if (bars > clipBars)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{own} · cut to {clipBars:0.##}");
        }

        double times = clipBars / bars;
        if (Math.Abs(times - 2) < 1e-6)
        {
            return $"{own} · twice";
        }

        return string.Create(CultureInfo.InvariantCulture, $"{own} · {times:0.#} times");
    }
}
