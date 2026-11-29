using System.Collections.ObjectModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Engine.Audio.Music;

namespace FlickerVoid.Editor.Core.Music;

/// <summary>
/// The lists under the side panel's tabs: the project's sounds to drop on a lane, each with its bars at the arrangement's tempo (and
/// the tempo its length says when that differs), and the project's arrangements to push over the one playing; both searched.
/// </summary>
public sealed partial class SoundListViewModel : ObservableObject
{
    private readonly MusicArrangement _arrangement;
    private readonly ClipCatalog _catalog;
    private readonly MusicEditorServices _services;

    public SoundListViewModel(MusicArrangement arrangement, ClipCatalog catalog, MusicEditorServices services)
    {
        _arrangement = arrangement;
        _catalog = catalog;
        _services = services;
        Refresh();
    }

    public ObservableCollection<SoundItem> Sounds { get; } = [];

    public ObservableCollection<SoundItem> Arrangements { get; } = [];

    [ObservableProperty]
    public partial string Search { get; set; } = string.Empty;

    /// <summary>The tab shown: 0 Sounds, 1 Arrangements.</summary>
    [ObservableProperty]
    public partial int Tab { get; set; }

    public string Hint => "Loops exported from your DAW keep their bars and tempo. A loop at another tempo is stretched to the arrangement without changing its pitch.";

    public void Refresh()
    {
        Sounds.Clear();
        Arrangements.Clear();
        foreach (string path in _services.Sounds())
        {
            if (Matches(path))
            {
                Sounds.Add(new SoundItem(path, Describe));
            }
        }

        foreach (string path in _services.Cues())
        {
            if (Matches(path))
            {
                Arrangements.Add(new SoundItem(path, DescribeArrangement));
            }
        }
    }

    /// <summary>The tempo a file would have if it were a whole number of the arrangement's bars long.</summary>
    public double FoundTempo(ClipInfo info)
    {
        double barSeconds = BarSeconds;
        double bars = Math.Max(1, Math.Round(info.Seconds / barSeconds));
        return bars * _arrangement.BeatsPerBar * 60 / info.Seconds;
    }

    private double BarSeconds => _arrangement.Tempo > 0 ? 60.0 / _arrangement.Tempo * _arrangement.BeatsPerBar : 1;

    partial void OnSearchChanged(string value) => Refresh();

    private bool Matches(string path) => Search.Length == 0 || path.Contains(Search, StringComparison.OrdinalIgnoreCase);

    /// <summary>A sound as the list shows it: "4 bars · 96", "87.4 → 96" when its length says another tempo, or "stinger".</summary>
    private string Describe(string path)
    {
        bool file = path.EndsWith(".wav", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".ogg", StringComparison.OrdinalIgnoreCase);
        if (!file || _arrangement.Tempo <= 0)
        {
            return "sound";
        }

        ClipInfo? info = _catalog.Find(path);
        if (info is null)
        {
            return "can't be read";
        }

        double found = FoundTempo(info);
        if (Math.Abs(found - _arrangement.Tempo) > 0.5)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{found:0.#} → {_arrangement.Tempo:0}");
        }

        double bars = Math.Max(1, Math.Round(info.Seconds / BarSeconds));
        string unit = bars == 1 ? "bar" : "bars";
        return string.Create(CultureInfo.InvariantCulture, $"{bars:0} {unit} · {_arrangement.Tempo:0}");
    }

    private static string DescribeArrangement(string path) => "arrangement";
}
