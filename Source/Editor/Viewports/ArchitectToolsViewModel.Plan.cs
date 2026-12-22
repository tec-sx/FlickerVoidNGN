using System;
using System.Globalization;

using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The picked wall's arc, the picked pillar, the Pillar tool's next pillar and the storey's corner
/// pillars, as the old building creator's Arc, Pillar, New pillars and storey rows had them.
/// </summary>
public sealed partial class ArchitectToolsViewModel
{
    public const int OutSide = 0;
    public const int InSide = 1;

    public bool ShowsArc
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return ShowsWallLength || (mode is not null && mode.Tool == ArchitectToolType.Arc && mode.SelectedWall is not null);
        }
    }

    public bool IsCurved
    {
        get
        {
            PlanWall? wall = GetWall();
            return wall is not null && wall.IsArc;
        }
    }

    public string CurveSummary
    {
        get
        {
            if (!IsCurved)
            {
                return "Straight";
            }

            return ArcSegments.ToString(CultureInfo.InvariantCulture) + " segments";
        }
    }

    public string PlanSummary
    {
        get
        {
            if (!IsCurved)
            {
                return "Straight";
            }

            return ArcSideIndex == OutSide ? "Outside" : "Inside";
        }
    }

    /// <summary>How far the arc's middle stands off its chord, shown without its side.</summary>
    public double ArcBulge
    {
        get
        {
            PlanWall? wall = GetWall();
            if (wall is null)
            {
                return 0;
            }

            return MathF.Abs(wall.Bulge);
        }
        set
        {
            PlanWall? wall = GetWall();
            if (wall is null || _refreshing)
            {
                return;
            }

            // A straight wall bends out, as the old editor's Arc did.
            float sign = -1;
            if (wall.Bulge > 0)
            {
                sign = 1;
            }

            float reach = (float)Math.Max(value, 0);
            SetBulge(wall, sign * reach, "Arc " + ArchitectMode.WallName(wall));
        }
    }

    public double ArcSegments
    {
        get
        {
            PlanWall? wall = GetWall();
            if (wall is null)
            {
                return PlanWall.DefaultSegments;
            }

            return wall.Segments;
        }
        set
        {
            PlanWall? wall = GetWall();
            if (wall is null || _refreshing)
            {
                return;
            }

            wall.Segments = Math.Clamp((int)Math.Round(value), PlanWall.MinimumSegments, PlanWall.MaximumSegments);
            Apply("Set " + ArchitectMode.WallName(wall) + "'s arc segments");
        }
    }

    /// <summary>Which way the arc bends: out of the wall's right (the outside of an outside wall), or in.</summary>
    public int ArcSideIndex
    {
        get
        {
            PlanWall? wall = GetWall();
            if (wall is not null && wall.Bulge > 0)
            {
                return InSide;
            }

            return OutSide;
        }
        set
        {
            PlanWall? wall = GetWall();
            if (wall is null || _refreshing || value < OutSide || value > InSide || value == ArcSideIndex || !wall.IsArc)
            {
                return;
            }

            float reach = MathF.Abs(wall.Bulge);
            float bulge = -reach;
            if (value == InSide)
            {
                bulge = reach;
            }

            SetBulge(wall, bulge, "Set " + ArchitectMode.WallName(wall) + "'s arc side");
        }
    }

    public string ArcChord
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            if (mode is null || wall is null)
            {
                return string.Empty;
            }

            float chord = PlanEdits.GetChord(mode.Storey, wall);
            return Metres(chord) + " m";
        }
    }

    public double MaximumBulge
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            PlanWall? wall = GetWall();
            if (mode is null || wall is null)
            {
                return 0;
            }

            return PlanEdits.GetChord(mode.Storey, wall) / 2;
        }
    }

    [RelayCommand]
    public void MakeStraight()
    {
        PlanWall? wall = GetWall();
        if (wall is not null)
        {
            SetBulge(wall, 0, "Straighten " + ArchitectMode.WallName(wall));
        }
    }

    public bool ShowsPillar
    {
        get { return GetPillar() is not null; }
    }

    public double PillarX
    {
        get
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is null)
            {
                return 0;
            }

            return pillar.X;
        }
        set
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is not null && !_refreshing)
            {
                pillar.X = (float)value;
                Apply("Move " + ArchitectMode.PillarName(pillar));
            }
        }
    }

    public double PillarZ
    {
        get
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is null)
            {
                return 0;
            }

            return pillar.Z;
        }
        set
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is not null && !_refreshing)
            {
                pillar.Z = (float)value;
                Apply("Move " + ArchitectMode.PillarName(pillar));
            }
        }
    }

    public double PillarSize
    {
        get
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is null)
            {
                return 0;
            }

            return pillar.Size;
        }
        set
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is not null && !_refreshing)
            {
                pillar.Size = (float)Math.Max(value, PlanPillar.MinimumSize);
                Apply("Set " + ArchitectMode.PillarName(pillar) + "'s size");
            }
        }
    }

    /// <summary>The pillar's shape: 0 square, 1 round.</summary>
    public int PillarShapeIndex
    {
        get
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is not null && pillar.Round)
            {
                return 1;
            }

            return 0;
        }
        set
        {
            PlanPillar? pillar = GetPillar();
            if (pillar is not null && !_refreshing && pillar.Round != (value == 1))
            {
                pillar.Round = value == 1;
                Apply("Set " + ArchitectMode.PillarName(pillar) + "'s shape");
            }
        }
    }

    /// <summary>Whether the Pillar tool is in hand: its next pillar's rows show.</summary>
    public bool ShowsNewPillar
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.EditsNewPillar;
        }
    }

    public double NewPillarSize
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return PlanPillar.DefaultSize;
            }

            return mode.PillarSize;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.PillarSize = (float)Math.Max(value, PlanPillar.MinimumSize);
            }
        }
    }

    public int NewPillarShapeIndex
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && mode.PillarRound)
            {
                return 1;
            }

            return 0;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.PillarRound = value == 1;
            }
        }
    }

    /// <summary>Whether a square pillar stands at every outside corner of the storey.</summary>
    public bool HasCornerPillars
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            return mode is not null && mode.Storey.CornerPillars;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing && mode.Storey.CornerPillars != value)
            {
                mode.Storey.CornerPillars = value;
                Apply(value ? "Stand corner pillars" : "Take the corner pillars out");
            }
        }
    }

    public double CornerPillarSize
    {
        get
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is null)
            {
                return PlanStorey.DefaultCornerPillarSize;
            }

            return mode.Storey.CornerPillarSize;
        }
        set
        {
            ArchitectMode? mode = _viewport.Architect;
            if (mode is not null && !_refreshing)
            {
                mode.Storey.CornerPillarSize = (float)Math.Max(value, 0.1);
                Apply("Set the corner pillars' size");
            }
        }
    }

    private PlanPillar? GetPillar()
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return null;
        }

        return mode.EditedPillar;
    }

    private void SetBulge(PlanWall wall, float bulge, string name)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is null)
        {
            return;
        }

        PlanEdits.SetBulge(mode.Storey, wall.Id, bulge, mode.Clearance);
        mode.Apply(name);
    }

    private static string PillarDetail(PlanPillar pillar)
    {
        string shape = "Square pillar";
        if (pillar.Round)
        {
            shape = "Round pillar";
        }

        return shape + " · " + pillar.Size.ToString("0.00", CultureInfo.InvariantCulture) + " m";
    }
}
