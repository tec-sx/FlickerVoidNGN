using System;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Game;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Editor.Core.Landscape;

/// <summary>One of the project's plants as a tile of the palette: its picture, whether it is in hand, and the rule it is planted by.</summary>
public sealed class FoliagePlantChoice : ObservableObject
{
    private readonly FoliageToolSettings _settings;
    private bool _isChosen;
    private bool _isActive;
    private PlantPicture? _picture;

    public FoliagePlantChoice(FoliageToolSettings settings, string path)
    {
        _settings = settings;
        Path = path;
        Name = System.IO.Path.GetFileNameWithoutExtension(path);
        Rule = PlantRule.Of(path);
        Action toggle = Toggle;
        ToggleCommand = new RelayCommand(toggle);
    }

    public string Path { get; }

    public string Name { get; }

    public PlantRule Rule { get; internal set; }

    public IRelayCommand ToggleCommand { get; }

    /// <summary>Whether the tools lay and take it.</summary>
    public bool IsChosen
    {
        get { return _isChosen; }
        internal set { SetProperty(ref _isChosen, value); }
    }

    /// <summary>Whether its rule shows and Single stands it: the one chosen last.</summary>
    public bool IsActive
    {
        get { return _isActive; }
        internal set { SetProperty(ref _isActive, value); }
    }

    /// <summary>What it looks like; null until it is drawn, and where the game draws nothing.</summary>
    public PlantPicture? Picture
    {
        get { return _picture; }
        internal set { SetProperty(ref _picture, value); }
    }

    /// <summary>Whether its picture is of its file as that is now.</summary>
    internal bool IsDrawn { get; set; }

    /// <summary>How much of its places it takes, in percent.</summary>
    public double Share
    {
        get { return Math.Round(Rule.Density * 100.0, 1); }
        set
        {
            PlantRule rule = Rule;
            rule.Density = (float)(value / 100);
            _settings.SetRule(this, in rule);
        }
    }

    /// <summary>Tells the views that its rule is another.</summary>
    internal void Tell()
    {
        OnPropertyChanged(nameof(Share));
    }

    private void Toggle()
    {
        _settings.Toggle(this);
    }
}
