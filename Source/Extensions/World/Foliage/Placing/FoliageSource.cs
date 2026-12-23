using System;
using System.Numerics;

namespace Straylight.Extensions.Foliage.Placing;

/// <summary>What an entity makes grow: one plant where it stands, or an area round it filled by rules, or what was painted.</summary>
internal struct FoliageSource
{
    /// <summary>The rules of an area, the first placed first; one rule of a single plant, and the palette of a field.</summary>
    public PlantRule[] Rules;
    public bool IsSingle;

    /// <summary>The individual a single plant is, or -1 for one picked by its place, and its scale.</summary>
    public int Variant;
    public float Scale;

    /// <summary>What a brush painted, where it is that; its plants are the rules'.</summary>
    public FoliageField? Field;

    /// <summary>A disc of the radius, else a box of the size turned with the entity.</summary>
    public bool IsDisc;
    public Vector2 Size;
    public float Radius;

    /// <summary>The corners of an area drawn by hand, across and down from its entity; null for a disc or a box.</summary>
    public Vector2[]? Outline;

    /// <summary>How far above and below the entity the ground is looked for.</summary>
    public float Height;
    public int Seed;

    /// <summary>Where the entity stood when its plants were last placed; all zeros while it is inactive.</summary>
    public Matrix4x4 Place;

    /// <summary>How far its plants reach from its middle.</summary>
    public readonly float Reach
    {
        get
        {
            if (IsSingle)
            {
                return 0.01f;
            }

            if (Outline is not null)
            {
                return FindReach(Outline);
            }

            if (IsDisc)
            {
                return Radius;
            }

            return Size.Length() / 2;
        }
    }

    /// <summary>Whether a place in the world is inside the area.</summary>
    public readonly bool Holds(float x, float z)
    {
        float across = x - Place.M41;
        float down = z - Place.M43;
        if (Outline is not null)
        {
            float area = Place.M11 * Place.M33 - Place.M13 * Place.M31;
            float ownX = (across * Place.M33 - down * Place.M31) / area;
            float ownZ = (down * Place.M11 - across * Place.M13) / area;
            return IsInside(Outline, ownX, ownZ);
        }

        if (IsDisc)
        {
            return across * across + down * down <= Radius * Radius;
        }

        Vector2 right = Vector2.Normalize(new Vector2(Place.M11, Place.M13) + new Vector2(1e-9f, 0));
        float along = across * right.X + down * right.Y;
        float over = down * right.X - across * right.Y;
        return MathF.Abs(along) <= Size.X / 2 && MathF.Abs(over) <= Size.Y / 2;
    }

    // As far as its farthest corner, scaled as its entity is.
    private readonly float FindReach(Vector2[] outline)
    {
        float farthest = 0;
        for (int i = 0; i < outline.Length; i++)
        {
            farthest = MathF.Max(farthest, outline[i].Length());
        }

        float across = new Vector2(Place.M11, Place.M13).Length();
        float down = new Vector2(Place.M31, Place.M33).Length();
        return MathF.Max(farthest * MathF.Max(across, down), 0.01f);
    }

    private static bool IsInside(Vector2[] outline, float x, float z)
    {
        bool isInside = false;
        Vector2 last = outline[outline.Length - 1];
        for (int i = 0; i < outline.Length; i++)
        {
            Vector2 next = outline[i];
            if (next.Y > z != last.Y > z && x < (last.X - next.X) * (z - next.Y) / (last.Y - next.Y) + next.X)
            {
                isInside = !isInside;
            }

            last = next;
        }

        return isInside;
    }
}
