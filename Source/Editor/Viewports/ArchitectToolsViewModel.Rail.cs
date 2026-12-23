using System.Collections.Generic;

using Straylight.Editor.Core.Architect;

namespace Straylight.Editor.Viewports;

public sealed partial class ArchitectToolsViewModel
{
    private static readonly ArchitectTabType[] TabList = new ArchitectTabType[] { ArchitectTabType.Tool, ArchitectTabType.Selected, ArchitectTabType.Storey };

    private ArchitectTabType _tab = ArchitectTabType.Tool;
    private object? _followedPart;
    private ArchitectToolType _followedTool;
    private bool _followedDraft;

    /// <summary>The categories on the Tool tab's side rail inside a building.</summary>
    public IReadOnlyList<ArchitectTabType> Tabs
    {
        get { return TabList; }
    }

    /// <summary>The category whose cards show: picking a part brings Selected forward, taking a tool with settings brings Tool.</summary>
    public ArchitectTabType Tab
    {
        get { return _tab; }
        set
        {
            if (_tab == value)
            {
                return;
            }

            _tab = value;
            OnPropertyChanged(string.Empty);
        }
    }

    /// <summary>The chosen category's name, over its cards.</summary>
    public string TabTitle
    {
        get { return ArchitectTabIcons.FindName(_tab); }
    }

    public bool IsToolTab
    {
        get { return _tab == ArchitectTabType.Tool; }
    }

    public bool IsSelectedTab
    {
        get { return _tab == ArchitectTabType.Selected; }
    }

    public bool IsStoreyTab
    {
        get { return _tab == ArchitectTabType.Storey; }
    }

    /// <summary>The opening's cards: on the Tool tab for the next one the tool places, on Selected for a placed one picked.</summary>
    public bool ShowsOpeningCards
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null || !ShowsOpening)
            {
                return false;
            }

            if (mode.EditsDraft)
            {
                return IsToolTab;
            }

            return IsSelectedTab;
        }
    }

    /// <summary>Whether the Tool tab has a card: the next opening, door or pillar the tool places, or the fittings to choose from.</summary>
    public bool HasToolCards
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            bool next = mode is not null && ((mode.EditedStairs is not null && mode.SelectedStairs is null) || (mode.EditedRoof is not null && mode.SelectedRoof is null)
                || (mode.EditedElevator is not null && mode.SelectedElevator is null));
            return mode is not null && (next || mode.EditsDraft || mode.EditsNewPillar || ShowsFittings);
        }
    }

    /// <summary>Whether a part is picked, so Selected has cards.</summary>
    public bool HasSelectedCards
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && !mode.EditsDraft && GetPicked(mode) is not null;
        }
    }

    // Brings forward the category of what changed since the last refresh: a newly picked part, or a tool taken that has settings.
    private void FollowMode(ArchitectMode mode)
    {
        object? picked = GetPicked(mode);
        bool draft = mode.EditsDraft || mode.EditsNewPillar || mode.Tool == ArchitectToolType.Stairs || mode.Tool == ArchitectToolType.Elevator || mode.Tool == ArchitectToolType.Roof;
        if (picked is not null && !mode.EditsDraft && picked != _followedPart)
        {
            _tab = ArchitectTabType.Selected;
        }
        else if (draft && (!_followedDraft || mode.Tool != _followedTool))
        {
            _tab = ArchitectTabType.Tool;
        }

        _followedPart = picked;
        _followedTool = mode.Tool;
        _followedDraft = draft;
    }

    private static object? GetPicked(ArchitectMode mode)
    {
        if (mode.SelectedOpening is not null)
        {
            return mode.SelectedOpening;
        }

        if (mode.SelectedWall is not null)
        {
            return mode.SelectedWall;
        }

        if (mode.SelectedRoom is not null)
        {
            return mode.SelectedRoom;
        }

        if (mode.SelectedStairs is not null)
        {
            return mode.SelectedStairs;
        }

        if (mode.SelectedElevator is not null)
        {
            return mode.SelectedElevator;
        }

        if (mode.SelectedHole is not null)
        {
            return mode.SelectedHole;
        }

        if (mode.SelectedRoof is not null)
        {
            return mode.SelectedRoof;
        }

        return mode.SelectedPillar;
    }
}
