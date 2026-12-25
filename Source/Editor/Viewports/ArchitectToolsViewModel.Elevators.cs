using System;
using System.Collections.Generic;
using System.Globalization;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <content>The cards of an elevator: its form and size, the storeys it stops at, and where it rests.</content>
public sealed partial class ArchitectToolsViewModel
{
    private static readonly IReadOnlyList<ElevatorStopRow> NoStops = Array.Empty<ElevatorStopRow>();

    public bool ShowsElevatorCard
    {
        get { return ShowsPart(GetElevator() is not null, _viewport.Architect?.SelectedElevator is not null); }
    }

    /// <summary>Only an elevator that stands has stops to choose; the next one goes through every storey.</summary>
    public bool ShowsElevatorStops
    {
        get { return IsSelectedTab && _viewport.Architect?.SelectedElevator is not null; }
    }

    public string? ElevatorKey
    {
        get { return _viewport.GetGesture(Core.Architect.ArchitectTools.Elevator); }
    }

    public string ElevatorSummary
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanElevator? elevator = GetElevator();
            if (mode is null || elevator is null)
            {
                return string.Empty;
            }

            return mode.DescribeElevator(elevator);
        }
    }

    public int ElevatorKindIndex
    {
        get { return GetElevator()?.Platform == true ? 1 : 0; }
        set
        {
            PlanElevator? elevator = GetElevator();
            bool platform = value == 1;
            if (elevator is not null && !_refreshing && value >= 0 && elevator.Platform != platform)
            {
                elevator.Platform = platform;
                ApplyElevator("Change the elevator's form");
            }
        }
    }

    public double ElevatorWidth
    {
        get { return GetElevator()?.Width ?? PlanElevator.DefaultSize; }
        set
        {
            PlanElevator? elevator = GetElevator();
            if (elevator is not null && !_refreshing)
            {
                elevator.Width = (float)Math.Clamp(value, 1, 6);
                ApplyElevator("Set the elevator's width");
            }
        }
    }

    public double ElevatorDepth
    {
        get { return GetElevator()?.Depth ?? PlanElevator.DefaultSize; }
        set
        {
            PlanElevator? elevator = GetElevator();
            if (elevator is not null && !_refreshing)
            {
                elevator.Depth = (float)Math.Clamp(value, 1, 6);
                ApplyElevator("Set the elevator's depth");
            }
        }
    }

    public double ElevatorSpeed
    {
        get { return GetElevator()?.Speed ?? PlanElevator.DefaultSpeed; }
        set
        {
            PlanElevator? elevator = GetElevator();
            if (elevator is not null && !_refreshing)
            {
                elevator.Speed = (float)Math.Clamp(value, 0.2, 6);
                ApplyElevator("Set the elevator's speed");
            }
        }
    }

    /// <summary>The storeys with a switch for each, the highest first.</summary>
    public IReadOnlyList<ElevatorStopRow> ElevatorStops
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null || mode.SelectedElevator is null)
            {
                return NoStops;
            }

            List<ElevatorStopRow> rows = new List<ElevatorStopRow>();
            for (int i = mode.Plan.Storeys.Count - 1; i >= 0; i--)
            {
                string name = mode.Plan.GetName(i);
                rows.Add(new ElevatorStopRow(mode, i, name));
            }

            return rows;
        }
    }

    /// <summary>The names of the storeys it stops at, the lowest first, one of which it rests at.</summary>
    public IReadOnlyList<string> ElevatorRests
    {
        get
        {
            List<string> names = new List<string>();
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null || mode.SelectedElevator is null)
            {
                return names;
            }

            for (int i = 0; i < mode.Plan.Storeys.Count; i++)
            {
                if (mode.StopsAt(mode.SelectedElevator, i))
                {
                    names.Add(mode.Plan.GetName(i));
                }
            }

            return names;
        }
    }

    public string? ElevatorRest
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null || mode.SelectedElevator is null)
            {
                return null;
            }

            int storey = mode.Plan.IndexOf(mode.SelectedElevator.Rests);
            if (storey < 0)
            {
                return null;
            }

            return mode.Plan.GetName(storey);
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null || mode.SelectedElevator is null || _refreshing || value is null || value == ElevatorRest)
            {
                return;
            }

            for (int i = 0; i < mode.Plan.Storeys.Count; i++)
            {
                if (mode.Plan.GetName(i) == value)
                {
                    mode.SelectedElevator.Rests = mode.Plan.Storeys[i].Id;
                    ApplyElevator("Set where the elevator rests");
                    return;
                }
            }
        }
    }

    private static string ElevatorName(PlanElevator elevator)
    {
        return "Elevator " + elevator.Id.ToString(CultureInfo.InvariantCulture);
    }

    private PlanElevator? GetElevator()
    {
        return _viewport.Architect?.EditedElevator;
    }

    private void ApplyElevator(string name)
    {
        _viewport.Architect?.ApplyElevator(name);
    }
}
