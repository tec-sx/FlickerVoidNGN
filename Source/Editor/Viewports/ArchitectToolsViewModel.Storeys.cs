using System;
using System.Collections.Generic;
using System.Globalization;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <content>The storeys, and the cards of stairs, holes and roofs.</content>
public sealed partial class ArchitectToolsViewModel
{
    private List<StoreyRow> _storeyRows = new List<StoreyRow>();

    /// <summary>The building's storeys, the highest first.</summary>
    public IReadOnlyList<StoreyRow> StoreyRows
    {
        get { return _storeyRows; }
    }

    public StoreyRow? SelectedStorey
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return null;
            }

            int row = _storeyRows.Count - 1 - mode.StoreyIndex;
            if (row < 0 || row >= _storeyRows.Count)
            {
                return null;
            }

            return _storeyRows[row];
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && value is not null && !_refreshing)
            {
                mode.ChooseStorey(value.Index);
            }
        }
    }

    /// <summary>Whether the house shows as the game opens it, in place of all of it up to the storey.</summary>
    public bool CutsLikeGame
    {
        get { return _viewport.Architect?.CutsLikeGame ?? false; }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.CutsLikeGame = value;
            }
        }
    }

    public string AddStoreyTip
    {
        get { return "Add a storey above, with the same outside walls (" + _viewport.GetGesture(Core.Architect.ArchitectTools.AddStorey) + ")"; }
    }

    public string AddCellarTip
    {
        get { return "Add a cellar under the building (" + _viewport.GetGesture(Core.Architect.ArchitectTools.AddCellar) + ")"; }
    }

    public string CopyStoreyTip
    {
        get { return "Copy this storey up, with its walls, doors and rooms (" + _viewport.GetGesture(Core.Architect.ArchitectTools.CopyStorey) + ")"; }
    }

    public string StoreyName
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return string.Empty;
            }

            return mode.Plan.GetName(mode.StoreyIndex);
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.RenameStorey(value ?? string.Empty);
            }
        }
    }

    public bool ShowsStairsCards
    {
        get { return ShowsPart(GetStairs() is not null, _viewport.Architect?.SelectedStairs is not null); }
    }

    public string? StairsKey
    {
        get { return _viewport.GetGesture(Core.Architect.ArchitectTools.Stairs); }
    }

    /// <summary>How many steps the stairs have and how high, or why they cannot be made.</summary>
    public string StairsSummary
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanStairs? stairs = GetStairs();
            if (mode is null || stairs is null)
            {
                return string.Empty;
            }

            return mode.DescribeStairs(stairs);
        }
    }

    public int StairsKindIndex
    {
        get { return (int)(GetStairs()?.Kind ?? StairsKindType.Straight); }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && value >= 0 && (int)stairs.Kind != value)
            {
                stairs.Kind = (StairsKindType)value;
                ApplyStairs("Change the stairs' form");
            }
        }
    }

    public bool TurnsStairs
    {
        get { return StairsKindIndex != (int)StairsKindType.Straight; }
    }

    public int StairsTurnIndex
    {
        get
        {
            PlanStairs? stairs = GetStairs();
            return stairs is not null && stairs.TurnsRight ? 1 : 0;
        }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && value >= 0 && stairs.TurnsRight != (value == 1))
            {
                stairs.TurnsRight = value == 1;
                ApplyStairs("Turn the stairs the other way");
            }
        }
    }

    public bool ShowsWinders
    {
        get { return StairsKindIndex == (int)StairsKindType.L; }
    }

    public int StairsCornerIndex
    {
        get
        {
            PlanStairs? stairs = GetStairs();
            return stairs is not null && stairs.Winders ? 1 : 0;
        }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && value >= 0 && stairs.Winders != (value == 1))
            {
                stairs.Winders = value == 1;
                ApplyStairs("Change the stairs' corner");
            }
        }
    }

    public double StairsWidth
    {
        get { return GetStairs()?.Width ?? PlanStairs.DefaultWidth; }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing)
            {
                stairs.Width = (float)Math.Clamp(value, 0.6, 6);
                ApplyStairs("Set the stairs' width");
            }
        }
    }

    public double StairsRise
    {
        get { return GetStairs()?.Rise ?? PlanStairs.DefaultRise; }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing)
            {
                stairs.Rise = (float)Math.Clamp(value, 0.1, 0.25);
                ApplyStairs("Set how high the steps are");
            }
        }
    }

    public double StairsTread
    {
        get { return GetStairs()?.Tread ?? PlanStairs.DefaultTread; }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing)
            {
                stairs.Tread = (float)Math.Clamp(value, 0.2, 0.6);
                ApplyStairs("Set how deep the steps are");
            }
        }
    }

    public int StairsBelowIndex
    {
        get
        {
            PlanStairs? stairs = GetStairs();
            return stairs is not null && stairs.Open ? 1 : 0;
        }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && value >= 0 && stairs.Open != (value == 1))
            {
                stairs.Open = value == 1;
                ApplyStairs("Change what is under the stairs");
            }
        }
    }

    public int StairsRailingIndex
    {
        get { return (int)(GetStairs()?.Railing ?? RailSideType.Both); }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && value >= 0 && (int)stairs.Railing != value)
            {
                stairs.Railing = (RailSideType)value;
                ApplyStairs("Change the stairs' railing");
            }
        }
    }

    public bool StairsHoleRailing
    {
        get { return GetStairs()?.HoleRailing ?? true; }
        set
        {
            PlanStairs? stairs = GetStairs();
            if (stairs is not null && !_refreshing && stairs.HoleRailing != value)
            {
                stairs.HoleRailing = value;
                ApplyStairs("Change the railing round the opening");
            }
        }
    }

    public bool ShowsHoleCard
    {
        get { return IsSelectedTab && _viewport.Architect?.SelectedHole is not null; }
    }

    public bool HoleRailing
    {
        get { return _viewport.Architect?.SelectedHole?.Railing ?? true; }
        set
        {
            PlanHole? hole = _viewport.Architect?.SelectedHole;
            if (hole is not null && !_refreshing && hole.Railing != value)
            {
                hole.Railing = value;
                Apply("Change the hole's railing");
            }
        }
    }

    public bool ShowsRoofCard
    {
        get { return ShowsPart(GetRoof() is not null, _viewport.Architect?.SelectedRoof is not null); }
    }

    public string? RoofKey
    {
        get { return _viewport.GetGesture(Core.Architect.ArchitectTools.Roof); }
    }

    public int RoofKindIndex
    {
        get { return (int)(GetRoof()?.Kind ?? RoofKindType.Hip); }
        set
        {
            PlanRoof? roof = GetRoof();
            if (roof is not null && !_refreshing && value >= 0 && (int)roof.Kind != value)
            {
                roof.Kind = (RoofKindType)value;
                ApplyRoof("Change the roof's form");
            }
        }
    }

    public bool IsRoofPitched
    {
        get { return RoofKindIndex != (int)RoofKindType.Flat; }
    }

    public double RoofPitch
    {
        get { return GetRoof()?.Pitch ?? PlanRoof.DefaultPitch; }
        set
        {
            PlanRoof? roof = GetRoof();
            if (roof is not null && !_refreshing)
            {
                roof.Pitch = (float)Math.Clamp(value, 5, 70);
                ApplyRoof("Set the roof's pitch");
            }
        }
    }

    public double RoofOverhang
    {
        get { return GetRoof()?.Overhang ?? PlanRoof.DefaultOverhang; }
        set
        {
            PlanRoof? roof = GetRoof();
            if (roof is not null && !_refreshing)
            {
                roof.Overhang = (float)Math.Clamp(value, 0, 2);
                ApplyRoof("Set how far the roof reaches");
            }
        }
    }

    public double RoofThickness
    {
        get { return GetRoof()?.Thickness ?? PlanRoof.DefaultThickness; }
        set
        {
            PlanRoof? roof = GetRoof();
            if (roof is not null && !_refreshing)
            {
                roof.Thickness = (float)Math.Clamp(value, 0.05, 1);
                ApplyRoof("Set the roof's thickness");
            }
        }
    }

    public double RoofParapet
    {
        get { return GetRoof()?.Parapet ?? PlanRoof.DefaultParapet; }
        set
        {
            PlanRoof? roof = GetRoof();
            if (roof is not null && !_refreshing)
            {
                roof.Parapet = (float)Math.Clamp(value, 0, 2);
                ApplyRoof("Set the roof's rim");
            }
        }
    }

    [RelayCommand]
    public void AddStorey()
    {
        _viewport.Architect?.AddStorey();
    }

    [RelayCommand]
    public void AddCellar()
    {
        _viewport.Architect?.AddCellar();
    }

    [RelayCommand]
    public void CopyStorey()
    {
        _viewport.Architect?.CopyStorey();
    }

    [RelayCommand]
    public void DeleteStorey()
    {
        _viewport.Architect?.DeleteStorey();
    }

    // The next one a tool makes shows on the Tool tab, one picked on Selected.
    private bool ShowsPart(bool exists, bool isPicked)
    {
        if (!exists)
        {
            return false;
        }

        if (isPicked)
        {
            return IsSelectedTab;
        }

        return IsToolTab;
    }

    private PlanStairs? GetStairs()
    {
        return _viewport.Architect?.EditedStairs;
    }

    private PlanRoof? GetRoof()
    {
        return _viewport.Architect?.EditedRoof;
    }

    private void ApplyStairs(string name)
    {
        _viewport.Architect?.ApplyStairs(name);
    }

    private void ApplyRoof(string name)
    {
        _viewport.Architect?.ApplyRoof(name);
    }

    private void RefreshStoreys(ArchitectMode mode)
    {
        BuildingPlan plan = mode.Plan;
        bool same = _storeyRows.Count == plan.Storeys.Count;
        for (int i = 0; same && i < _storeyRows.Count; i++)
        {
            same = _storeyRows[i].Name == plan.GetName(_storeyRows[i].Index);
        }

        if (same)
        {
            return;
        }

        List<StoreyRow> rows = new List<StoreyRow>();
        for (int i = plan.Storeys.Count - 1; i >= 0; i--)
        {
            string name = plan.GetName(i);
            StoreyRow row = new StoreyRow(i, name);
            rows.Add(row);
        }

        _storeyRows = rows;
    }

    private static string StairsName(PlanStairs stairs)
    {
        return "Stairs " + stairs.Id.ToString(CultureInfo.InvariantCulture);
    }

    // The storey's stairs and holes, and the building's elevators and roofs, after its other parts.
    private static void AddBetweenStoreys(ArchitectMode mode, List<ArchitectPart> parts)
    {
        PlanStorey storey = mode.Storey;
        for (int i = 0; i < storey.Stairs.Count; i++)
        {
            string name = StairsName(storey.Stairs[i]);
            parts.Add(new ArchitectPart(PlanPartType.Stairs, storey.Stairs[i].Id, name, "Stairs", 1));
        }

        for (int i = 0; i < storey.Holes.Count; i++)
        {
            string name = "Hole " + storey.Holes[i].Id.ToString(CultureInfo.InvariantCulture);
            parts.Add(new ArchitectPart(PlanPartType.Hole, storey.Holes[i].Id, name, "Hole", 1));
        }

        for (int i = 0; i < mode.Plan.Elevators.Count; i++)
        {
            string name = ElevatorName(mode.Plan.Elevators[i]);
            parts.Add(new ArchitectPart(PlanPartType.Elevator, mode.Plan.Elevators[i].Id, name, "Elevator", 1));
        }

        for (int i = 0; i < mode.Plan.Roofs.Count; i++)
        {
            string name = "Roof " + mode.Plan.Roofs[i].Id.ToString(CultureInfo.InvariantCulture);
            parts.Add(new ArchitectPart(PlanPartType.Roof, mode.Plan.Roofs[i].Id, name, "Roof", 1));
        }
    }
}
