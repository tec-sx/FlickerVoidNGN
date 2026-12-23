using System;
using System.Numerics;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>The numbers one <c>.slfoliage</c> grows its plants from, whole once a habit has filled them.</summary>
internal sealed class PlantFile
{
    public const string Extension = ".slfoliage";

    /// <summary>The trunk and three orders of branches off it.</summary>
    public const int MostOrders = 4;

    public PlantHabitType Habit;
    public int Seed = 1;
    public int Variants = 3;
    public string Species = string.Empty;
    public float Height;
    public float ScaleLeast = 0.85f;
    public float ScaleMost = 1.2f;

    /// <summary>It grows flat against an upright face.</summary>
    public bool OnWall;

    /// <summary>The trunk first; a tuft has none.</summary>
    public readonly BranchLevel[] Orders = new BranchLevel[MostOrders];
    public int OrderCount;

    /// <summary>Radians the trunk starts off upright, and how much wider its foot is.</summary>
    public float Lean;
    public float Flare;

    public CrownShapeType Crown;

    /// <summary>How branches bend: up above 0, down below it.</summary>
    public float Pull;

    /// <summary>Branches go on from their tips.</summary>
    public bool Tips;

    public LeafShape Leaves;
    public TuftShape Tuft;

    public Vector3 BarkColor;
    public Vector3 LeafColor;
    public Vector3 BlossomColor;
    public string BarkMaterial = PlantHabits.BarkMaterial;
    public string LeafMaterial = PlantHabits.LeafMaterial;

    public float Bend;
    public float Branch;
    public float Flutter;
    public float Touch;
    public float Fade;

    public bool CastsShadows = true;

    /// <summary>The share of the clumps whose inside throws a shadow.</summary>
    public float ShadowDensity;

    /// <summary>What its size on screen is multiplied by before a level of detail is picked.</summary>
    public float Detail;

    /// <summary>A body stands at the trunk.</summary>
    public bool Blocks;
    public float Stump;
    public bool FallsAsBody;
    public string FellSound = string.Empty;
    public string RustleSound = string.Empty;

    public bool IsTuft
    {
        get
        {
            return OrderCount == 0;
        }
    }

    public SwayProfile MakeSway(float radius)
    {
        SwayProfile sway = new SwayProfile();
        sway.Bend = Bend;
        sway.Branch = Branch;
        sway.Flutter = Flutter;
        sway.Touch = Touch;
        sway.Height = Height;
        sway.Radius = radius;
        sway.FadeTo = Fade;
        sway.Facing = Leaves.Facing;
        if (IsTuft)
        {
            // Of a tuft only the heads are cards, and a flower looks at whoever looks at it.
            sway.Facing = 1;
        }

        return sway;
    }
}
