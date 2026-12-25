using System;
using System.Collections.Generic;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Lists;

namespace Straylight.Editor.Viewports;

public sealed partial class ArchitectToolsViewModel
{
    private string _partSearch = string.Empty;
    private FilterPill? _partFilter;
    private List<ArchitectPart> _visibleParts = new List<ArchitectPart>();

    public IReadOnlyList<ArchitectPart> Parts { get; private set; } = Array.Empty<ArchitectPart>();

    public IReadOnlyList<ArchitectPart> VisibleParts
    {
        get { return _visibleParts; }
    }

    public IReadOnlyList<FilterPill> PartFilters { get; private set; } = Array.Empty<FilterPill>();

    public string PartSearch
    {
        get { return _partSearch; }
        set
        {
            if (_refreshing || !SetProperty(ref _partSearch, value ?? string.Empty))
            {
                return;
            }

            FilterParts(true);
        }
    }

    public FilterPill? PartFilter
    {
        get { return _partFilter; }
        set
        {
            if (_refreshing || !SetProperty(ref _partFilter, value))
            {
                return;
            }

            FilterParts(false);
        }
    }

    /// <summary>The viewport owns the pick; hiding its row leaves the pick alone.</summary>
    public ArchitectPart? SelectedPart
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null)
            {
                foreach (ArchitectPart part in _visibleParts)
                {
                    if (part.Type == mode.SelectedType && part.Id == mode.SelectedId)
                    {
                        return part;
                    }
                }
            }

            return null;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (_refreshing || mode is null || value is null || value == SelectedPart || !_visibleParts.Contains(value))
            {
                return;
            }

            mode.Select(value.Type, value.Id);
        }
    }

    [RelayCommand(CanExecute = nameof(CanRemoveListedPart))]
    public void RemoveListedPart(ArchitectPart? part)
    {
        if (CanRemoveListedPart(part))
        {
            RemovePart();
        }
    }

    private bool CanRemoveListedPart(ArchitectPart? part)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null || part is null || part != SelectedPart)
        {
            return false;
        }

        if (part.Type != PlanPartType.Wall)
        {
            return part.Type == PlanPartType.Opening || part.Type >= PlanPartType.Pillar;
        }

        if (mode.PickedWallIds.Count == 1 || _partSearch.Length == 0)
        {
            return true;
        }

        // Delete takes every wall picked in the viewport, not just the active row.
        int shown = 0;
        foreach (ArchitectPart row in _visibleParts)
        {
            if (row.Type == PlanPartType.Wall && mode.IsWallPicked(row.Id))
            {
                shown++;
            }
        }

        return shown == mode.PickedWallIds.Count;
    }

    private void ClearParts()
    {
        _partSearch = string.Empty;
        _partFilter = null;
        Parts = Array.Empty<ArchitectPart>();
        _visibleParts = new List<ArchitectPart>();
        PartFilters = Array.Empty<FilterPill>();
    }

    private void FilterParts(bool recount)
    {
        string search = _partSearch.Trim();
        object? key = _partFilter?.Key;
        List<ArchitectPart> shown = new List<ArchitectPart>();
        Span<int> counts = stackalloc int[(int)PlanPartType.Roof + 1];
        counts.Clear();
        int all = 0;
        foreach (ArchitectPart part in Parts)
        {
            if (!part.Name.Contains(search, StringComparison.OrdinalIgnoreCase) && !part.Kind.Contains(search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            all++;
            counts[(int)part.Type]++;
            if (key is null || part.Type == (PlanPartType)key)
            {
                shown.Add(part);
            }
        }

        _visibleParts = shown;
        if (recount)
        {
            PartFilters = new FilterPill[]
            {
                new FilterPill("All", all),
                new FilterPill("Rooms", counts[(int)PlanPartType.Room], PlanPartType.Room),
                new FilterPill("Walls", counts[(int)PlanPartType.Wall], PlanPartType.Wall),
                new FilterPill("Openings", counts[(int)PlanPartType.Opening], PlanPartType.Opening),
                new FilterPill("Pillars", counts[(int)PlanPartType.Pillar], PlanPartType.Pillar),
                new FilterPill("Stairs", counts[(int)PlanPartType.Stairs], PlanPartType.Stairs)
            };
            foreach (FilterPill filter in PartFilters)
            {
                if (Equals(key, filter.Key))
                {
                    _partFilter = filter;
                    break;
                }
            }
        }

        if (!_refreshing)
        {
            _refreshing = true;
            try
            {
                OnPropertyChanged(nameof(PartFilters));
                OnPropertyChanged(nameof(PartFilter));
                OnPropertyChanged(nameof(VisibleParts));
                OnPropertyChanged(nameof(SelectedPart));
                RemoveListedPartCommand.NotifyCanExecuteChanged();
            }
            finally
            {
                _refreshing = false;
            }
        }
    }
}
