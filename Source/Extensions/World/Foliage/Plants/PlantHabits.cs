using System.Numerics;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>Ready numbers for the kinds of plant there are, so a new plant is a habit and a seed.</summary>
internal static class PlantHabits
{
    public const string BarkMaterial = "Extensions/Foliage/Materials/Bark.slmat";
    public const string LeafMaterial = "Extensions/Foliage/Materials/Leaf.slmat";
    private const string EvergreenMaterial = "Extensions/Foliage/Materials/LeafEvergreen.slmat";
    private const string GrassMaterial = "Extensions/Foliage/Materials/Grass.slmat";

    public static PlantFile Make(PlantHabitType habit)
    {
        PlantFile file = new PlantFile();
        file.Habit = habit;
        switch (habit)
        {
            case PlantHabitType.Columnar:
                FillWood(file, 12, 0.95f, 0.2f, 0.25f, 0.07f, 0.15f);
                SetOrder(file, 1, 26, 28, 0.3f, 0.45f, 0.1f, 5, 4);
                SetOrder(file, 2, 3, 25, 0.5f, 0.6f, 0.3f, 3, 3);
                FillCrown(file, CrownShapeType.Taper, 0.9f, false, StrokeType.Pointed, 240, 0.85f, 0);
                file.LeafColor = new Vector3(0.12f, 0.21f, 0.07f);
                file.LeafMaterial = EvergreenMaterial;
                break;
            case PlantHabitType.Conifer:
                FillWood(file, 11, 1, 0.2f, 0.25f, 0.03f, 0.18f);
                SetOrder(file, 1, 40, 100, 0.34f, 0.35f, 0.1f, 5, 4);
                SetOrder(file, 2, 4, 55, 0.4f, 0.6f, 0.25f, 3, 3);
                FillCrown(file, CrownShapeType.Cone, -0.15f, false, StrokeType.Needle, 260, 0.95f, 0);
                file.LeafColor = new Vector3(0.085f, 0.19f, 0.11f);
                file.LeafMaterial = EvergreenMaterial;
                break;
            case PlantHabitType.Slender:
                FillWood(file, 10, 0.85f, 0.12f, 0.35f, 0.08f, 0.35f);
                SetOrder(file, 1, 13, 48, 0.36f, 0.4f, 0.32f, 5, 4);
                SetOrder(file, 2, 4, 45, 0.55f, 0.6f, 0.3f, 4, 3);
                SetOrder(file, 3, 3, 40, 0.5f, 0.65f, 0.3f, 3, 3);
                FillCrown(file, CrownShapeType.Flame, -0.2f, true, StrokeType.Pointed, 150, 0.8f, 3);
                file.LeafColor = new Vector3(0.3f, 0.42f, 0.1f);
                file.BarkColor = new Vector3(0.72f, 0.7f, 0.64f);
                file.Fade = 0.3f;
                break;
            case PlantHabitType.Weeping:
                FillWood(file, 8, 0.5f, 0.3f, 0.5f, 0.05f, 0.5f);
                SetOrder(file, 1, 7, 55, 0.75f, 0.5f, 0.4f, 7, 5);
                SetOrder(file, 2, 6, 55, 0.7f, 0.55f, 0.3f, 6, 4);
                SetOrder(file, 3, 3, 30, 0.9f, 0.6f, 0.3f, 5, 3);
                FillCrown(file, CrownShapeType.Hemisphere, -0.8f, true, StrokeType.Frond, 260, 0.95f, 4);
                file.LeafColor = new Vector3(0.29f, 0.41f, 0.12f);
                file.Touch = 0.2f;
                break;
            case PlantHabitType.City:
                FillWood(file, 6, 0.6f, 0.11f, 0.2f, 0.04f, 0.15f);
                SetOrder(file, 1, 8, 50, 0.45f, 0.5f, 0.6f, 5, 4);
                SetOrder(file, 2, 4, 45, 0.6f, 0.6f, 0.3f, 4, 3);
                FillCrown(file, CrownShapeType.Sphere, 0.3f, true, StrokeType.Broad, 120, 0.8f, 1);
                file.LeafColor = new Vector3(0.2f, 0.37f, 0.12f);
                break;
            case PlantHabitType.Dead:
                FillWood(file, 7, 0.6f, 0.25f, 0.6f, 0.02f, 0.08f);
                SetOrder(file, 1, 5, 60, 0.55f, 0.5f, 0.35f, 6, 5);
                SetOrder(file, 2, 3, 55, 0.5f, 0.6f, 0.3f, 5, 4);
                SetOrder(file, 3, 2, 45, 0.45f, 0.65f, 0.3f, 4, 3);
                FillCrown(file, CrownShapeType.Sphere, 0, true, StrokeType.Broad, 0, 0.9f, 1);
                for (int i = 0; i < PlantFile.MostOrders; i++)
                {
                    file.Orders[i].Gnarl *= 1.8f;
                }

                file.BarkColor = new Vector3(0.3f, 0.27f, 0.24f);
                file.Flutter = 0;
                file.Fade = 0.5f;
                break;
            case PlantHabitType.Bush:
                FillWood(file, 1.4f, 0.15f, 0.03f, 0, 0.1f, 0.12f);
                SetOrder(file, 1, 7, 55, 3.5f, 0.7f, 0.1f, 4, 3);
                SetOrder(file, 2, 3, 45, 0.6f, 0.6f, 0.3f, 3, 3);
                FillCrown(file, CrownShapeType.Hemisphere, 0.2f, true, StrokeType.Broad, 46, 0.62f, 1);
                file.LeafColor = new Vector3(0.2f, 0.34f, 0.12f);
                file.Touch = 0.3f;
                FillLow(file, 6);
                break;
            case PlantHabitType.Ivy:
                FillWood(file, 1.6f, 0.9f, 0.012f, 0, 0, 0.02f);
                SetOrder(file, 1, 8, 55, 0.6f, 0.7f, 0.02f, 4, 3);
                SetOrder(file, 2, 3, 50, 0.5f, 0.7f, 0.2f, 3, 3);
                FillCrown(file, CrownShapeType.Cylinder, 0.6f, true, StrokeType.Pointed, 60, 0.36f, 0);
                file.LeafColor = new Vector3(0.13f, 0.27f, 0.09f);
                file.Leaves.Facing = 0;
                file.Flutter = 0.02f;
                file.OnWall = true;
                FillLow(file, 6);
                break;
            case PlantHabitType.Grass:
                FillTuft(file, 0.45f, StrokeType.Blade, 5, 0.55f, 22, 0.3f, 0, 0.6f, 0.06f, 1, 16);
                file.LeafColor = new Vector3(0.27f, 0.4f, 0.12f);
                break;
            case PlantHabitType.Reed:
                FillTuft(file, 1.8f, StrokeType.Reed, 4, 0.7f, 8, 0.15f, 2, 0.35f, 0.12f, 0.8f, 8);
                file.LeafColor = new Vector3(0.3f, 0.36f, 0.14f);
                break;
            case PlantHabitType.Flower:
                FillTuft(file, 0.5f, StrokeType.Blade, 3, 0.35f, 15, 0.2f, 3, 0.4f, 0.05f, 1, 16);
                file.LeafColor = new Vector3(0.22f, 0.36f, 0.11f);
                file.BlossomColor = new Vector3(0.9f, 0.72f, 0.18f);
                break;
            default:
                FillWood(file, 9, 0.55f, 0.28f, 0.6f, 0.04f, 0.25f);
                SetOrder(file, 1, 7, 58, 0.62f, 0.55f, 0.35f, 6, 5);
                SetOrder(file, 2, 4, 50, 0.55f, 0.6f, 0.3f, 4, 4);
                SetOrder(file, 3, 3, 38, 0.5f, 0.65f, 0.3f, 3, 3);
                FillCrown(file, CrownShapeType.Sphere, 0.1f, true, StrokeType.Broad, 200, 1.05f, 5);
                break;
        }

        return file;
    }

    private static void FillWood(PlantFile file, float height, float length, float radius, float flare, float bend, float branch)
    {
        file.Height = height;
        file.OrderCount = 1;
        file.Orders[0].Count = 1;
        file.Orders[0].Length = length;
        file.Orders[0].Radius = radius;
        file.Orders[0].Gnarl = 0.08f;
        file.Orders[0].Taper = 0.55f;
        file.Orders[0].Sections = 10;
        file.Orders[0].Sides = 8;
        file.Lean = 0.04f;
        file.Flare = flare;
        file.BarkColor = new Vector3(0.22f, 0.17f, 0.13f);
        file.Bend = bend;
        file.Branch = branch;
        file.Flutter = 0.04f;
        file.Fade = 0.25f;
        file.Detail = 2;
        file.ShadowDensity = 0.35f;
        file.Blocks = true;
        file.Stump = 0.5f;
        file.FallsAsBody = true;
    }

    private static void SetOrder(PlantFile file, int order, int count, float angle, float length, float radius, float start, int sections, int sides)
    {
        ref BranchLevel level = ref file.Orders[order];
        level.Count = count;
        level.Angle = angle;
        level.Length = length;
        level.Radius = radius;
        level.Start = start;
        level.Sections = sections;
        level.Sides = sides;
        level.Gnarl = 0.12f + 0.06f * (order - 1);
        level.Taper = 0.7f + 0.15f * (order - 1);
        file.OrderCount = order + 1;
    }

    private static void FillCrown(PlantFile file, CrownShapeType crown, float pull, bool tips, StrokeType stroke, int clumps, float size, int masses)
    {
        file.Crown = crown;
        file.Pull = pull;
        file.Tips = tips;
        file.LeafColor = new Vector3(0.22f, 0.38f, 0.1f);
        file.BlossomColor = new Vector3(0.95f, 0.8f, 0.85f);
        file.Leaves.Stroke = stroke;
        file.Leaves.Clumps = clumps;
        file.Leaves.Size = size;
        file.Leaves.SizeVary = 0.25f;
        file.Leaves.Start = 0.25f;
        file.Leaves.Spread = 0.35f;
        file.Leaves.Masses = masses;
        file.Leaves.Shade = 0.55f;
        file.Leaves.Facing = 0.6f;
        file.Leaves.PaintSeed = 1;
        file.Leaves.Texture = string.Empty;
    }

    private static void FillLow(PlantFile file, float detail)
    {
        file.Detail = detail;
        file.Fade = 1;
        file.Blocks = false;
        file.Stump = 0;
        file.FallsAsBody = false;
    }

    private static void FillTuft(PlantFile file, float height, StrokeType stroke, int cards, float width, float lean, float curve, int heads, float bend, float branch, float touch, float detail)
    {
        file.Height = height;
        file.Variants = 2;
        file.ScaleLeast = 0.7f;
        file.ScaleMost = 1.3f;
        file.Tuft.Stroke = stroke;
        file.Tuft.Cards = cards;
        file.Tuft.Width = width;
        file.Tuft.Lean = lean;
        file.Tuft.Curve = curve;
        file.Tuft.Spread = 0.08f;
        file.Tuft.Heads = heads;
        file.Tuft.PaintSeed = 1;
        file.LeafMaterial = GrassMaterial;
        file.BlossomColor = new Vector3(0.32f, 0.2f, 0.1f);
        file.Leaves.Texture = string.Empty;
        file.Bend = bend;
        file.Branch = branch;
        file.Touch = touch;
        file.CastsShadows = false;
        FillLow(file, detail);
    }
}
