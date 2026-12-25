using System;
using System.Collections.Generic;

using Avalonia.Media;
using Avalonia.Media.Immutable;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Acts;
using Straylight.Editor.Music;

namespace Straylight.Editor.Acts;

/// <summary>A role or a thing in the Cast card: its colour and name, who stands in for it, and how tall they are shown.</summary>
public sealed class ActRoleRow : ObservableObject
{
    private readonly ActEditorViewModel _editor;
    private readonly IReadOnlyList<ActStandIn> _choices;
    private int _standIn;
    private float _size = 1;
    private float _ghostSize = ActEditorViewModel.Smallest;
    private bool _hasGhost;

    public ActRoleRow(ActEditorViewModel editor, string name, int index, bool isThing, IReadOnlyList<ActStandIn> choices, int standIn)
    {
        _editor = editor;
        _choices = choices;
        _standIn = standIn;
        Name = name;
        Index = index;
        IsThing = isThing;
        string[] names = new string[choices.Count];
        for (int i = 0; i < names.Length; i++)
        {
            names[i] = choices[i].Name;
        }

        StandIns = names;
        Color color = LayerTint.FindKey(ActColors.GetKey(index));
        Brush = new ImmutableSolidColorBrush(color);
        ChooseCommand = new RelayCommand(Choose);
    }

    public string Name { get; }

    /// <summary>Its number among the act's roles and things.</summary>
    public int Index { get; }

    public bool IsThing { get; }

    public IBrush Brush { get; }

    public IRelayCommand ChooseCommand { get; }

    public IReadOnlyList<string> StandIns { get; }

    /// <summary>Who of <see cref="StandIns"/> stands in; -1 for nobody.</summary>
    public int StandInIndex
    {
        get { return _standIn; }
        set
        {
            if (value >= 0 && SetProperty(ref _standIn, value))
            {
                _editor.ShowCast();
            }
        }
    }

    public ActStandIn? StandIn
    {
        get
        {
            if (_standIn < 0 || _standIn >= _choices.Count)
            {
                return null;
            }

            return _choices[_standIn];
        }
    }

    /// <summary>How tall they are shown, 1 as they are; the file doesn't keep it.</summary>
    public double Size
    {
        get { return Math.Round(_size, 2); }
        set
        {
            float size = Math.Clamp((float)value, ActEditorViewModel.Smallest, ActEditorViewModel.Tallest);
            if (SetProperty(ref _size, size))
            {
                _editor.ShowCast();
            }
        }
    }

    /// <summary>Whether they are played a second time beside the first, at another size, to see what a hand does then.</summary>
    public bool HasGhost
    {
        get { return _hasGhost; }
        set
        {
            if (SetProperty(ref _hasGhost, value))
            {
                _editor.ShowCast();
            }
        }
    }

    public double GhostSize
    {
        get { return Math.Round(_ghostSize, 2); }
        set
        {
            float size = Math.Clamp((float)value, ActEditorViewModel.Smallest, ActEditorViewModel.Tallest);
            if (SetProperty(ref _ghostSize, size) && _hasGhost)
            {
                _editor.ShowCast();
            }
        }
    }

    public bool IsChosen
    {
        get { return _editor.ChosenRole == Index; }
    }

    public void Show()
    {
        OnPropertyChanged(nameof(IsChosen));
    }

    private void Choose()
    {
        _editor.ChooseRole(Index);
    }
}
