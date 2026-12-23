using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>Reads a <c>.slfoliage</c>: its habit's numbers, and over them those the file names. What is wrong is told, and the nearest number that can be used taken.</summary>
internal static class PlantFileReader
{
    private static readonly string[] HabitNames = Enum.GetNames<PlantHabitType>();
    private static readonly string[] ShapeNames = Enum.GetNames<CrownShapeType>();
    private static readonly string[] StrokeNames = Enum.GetNames<StrokeType>();
    private static readonly string[] StandNames = new string[] { "ground", "wall" };

    public static PlantFile Read(JsonElement root, string path, List<string> problems)
    {
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        PlantHabitType habit = (PlantHabitType)fields.Word("habit"u8, HabitNames, (int)PlantHabitType.Round);
        PlantFile file = PlantHabits.Make(habit);
        file.Seed = fields.Int("seed"u8, file.Seed, 0, int.MaxValue);
        file.Variants = fields.Int("variants"u8, file.Variants, 1, 4);
        file.Species = fields.Text("species"u8, string.Empty);
        file.Height = fields.Number("height"u8, file.Height, 0.05f, 40);
        Vector2 scale = ReadRange(fields, "scale"u8, new Vector2(file.ScaleLeast, file.ScaleMost), 0.25f, 4);
        file.ScaleLeast = scale.X;
        file.ScaleMost = scale.Y;
        int stands = 0;
        if (file.OnWall)
        {
            stands = 1;
        }

        file.OnWall = fields.Word("stands"u8, StandNames, stands) == 1;
        if (file.IsTuft)
        {
            ReadTuft(fields.Inside("tuft"u8), file);
        }
        else
        {
            ReadTrunk(fields.Inside("trunk"u8), file);
            ReadBranches(fields.Inside("branches"u8), file);
            ReadLeaves(fields.Inside("leaves"u8), file);
        }

        FieldReader colors = fields.Inside("colors"u8);
        file.BarkColor = ReadColor(colors, "bark"u8, file.BarkColor);
        file.LeafColor = ReadColor(colors, "leaf"u8, file.LeafColor);
        file.BlossomColor = ReadColor(colors, "blossom"u8, file.BlossomColor);
        FieldReader materials = fields.Inside("materials"u8);
        file.BarkMaterial = materials.Text("bark"u8, file.BarkMaterial);
        file.LeafMaterial = materials.Text("leaf"u8, file.LeafMaterial);
        FieldReader wind = fields.Inside("wind"u8);
        file.Bend = wind.Number("bend"u8, file.Bend, 0, 1);
        file.Branch = wind.Number("branch"u8, file.Branch, 0, 2);
        file.Flutter = wind.Number("flutter"u8, file.Flutter, 0, 0.3f);
        file.Touch = fields.Number("touch"u8, file.Touch, 0, 1);
        file.Fade = fields.Number("fade"u8, file.Fade, 0, 1);
        FieldReader shadow = fields.Inside("shadow"u8);
        file.CastsShadows = shadow.Switch("casts"u8, file.CastsShadows);
        file.ShadowDensity = shadow.Number("density"u8, file.ShadowDensity, 0, 1);
        file.Detail = fields.Number("detail"u8, file.Detail, 0.25f, 64);
        file.Blocks = fields.Switch("blocks"u8, file.Blocks);
        FieldReader fells = fields.Inside("fells"u8);
        file.Stump = fells.Number("stump"u8, file.Stump, 0, 3);
        file.FallsAsBody = fells.Switch("trunk"u8, file.FallsAsBody);
        FieldReader sounds = fields.Inside("sounds"u8);
        file.FellSound = sounds.Text("fell"u8, string.Empty);
        file.RustleSound = sounds.Text("rustle"u8, string.Empty);
        fields.TellUnread();
        return file;
    }

    /// <summary>Two numbers, the least first; told and turned round when they are the wrong way, and held inside what they take.</summary>
    internal static Vector2 ReadRange(FieldReader fields, ReadOnlySpan<byte> name, Vector2 fallback, float least, float most)
    {
        Span<float> pair = stackalloc float[2];
        pair[0] = fallback.X;
        pair[1] = fallback.Y;
        fields.Numbers(name, pair);
        float low = Math.Clamp(MathF.Min(pair[0], pair[1]), least, most);
        float high = Math.Clamp(MathF.Max(pair[0], pair[1]), least, most);
        if (low != pair[0] || high != pair[1])
        {
            fields.Tell(name, "is not a least and a most inside what it takes, so the nearest are used.");
        }

        return new Vector2(low, high);
    }

    private static void ReadTrunk(FieldReader trunk, PlantFile file)
    {
        ref BranchLevel order = ref file.Orders[0];
        order.Length = trunk.Number("length"u8, order.Length, 0.1f, 1);
        order.Radius = trunk.Number("radius"u8, order.Radius, 0.005f, 2);
        order.Taper = trunk.Number("taper"u8, order.Taper, 0, 1);
        order.Gnarl = trunk.Number("gnarl"u8, order.Gnarl, 0, 0.5f);
        order.Sections = trunk.Int("sections"u8, order.Sections, 2, 24);
        order.Sides = trunk.Int("sides"u8, order.Sides, 3, 16);
        file.Flare = trunk.Number("flare"u8, file.Flare, 0, 2);
        file.Lean = trunk.Number("lean"u8, file.Lean, 0, 0.6f);
        trunk.TellUnread();
    }

    private static void ReadBranches(FieldReader branches, PlantFile file)
    {
        int levels = branches.Int("levels"u8, file.OrderCount - 1, 0, PlantFile.MostOrders - 1);
        for (int i = file.OrderCount; i <= levels; i++)
        {
            file.Orders[i] = file.Orders[i - 1];
        }

        file.OrderCount = levels + 1;
        file.Crown = (CrownShapeType)branches.Word("shape"u8, ShapeNames, (int)file.Crown);
        file.Tips = branches.Switch("tips"u8, file.Tips);
        file.Pull = branches.Number("pull"u8, file.Pull, -1, 1);
        if (levels > 0)
        {
            Span<float> read = stackalloc float[levels];
            Span<BranchLevel> orders = new Span<BranchLevel>(file.Orders, 1, levels);
            for (int i = 0; i < levels; i++)
            {
                read[i] = orders[i].Count;
            }

            ReadEach(branches, "count"u8, read, 1, 40);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Count = (int)read[i];
                read[i] = orders[i].Angle;
            }

            ReadEach(branches, "angle"u8, read, 0, 150);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Angle = read[i];
                read[i] = orders[i].Length;
            }

            ReadEach(branches, "length"u8, read, 0.05f, 4);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Length = read[i];
                read[i] = orders[i].Radius;
            }

            ReadEach(branches, "radius"u8, read, 0.1f, 1);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Radius = read[i];
                read[i] = orders[i].Start;
            }

            ReadEach(branches, "start"u8, read, 0, 0.95f);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Start = read[i];
                read[i] = orders[i].Gnarl;
            }

            ReadEach(branches, "gnarl"u8, read, 0, 0.6f);
            for (int i = 0; i < levels; i++)
            {
                orders[i].Gnarl = read[i];
            }
        }

        branches.TellUnread();
    }

    private static void ReadLeaves(FieldReader leaves, PlantFile file)
    {
        ref LeafShape shape = ref file.Leaves;
        shape.Stroke = (StrokeType)leaves.Word("shape"u8, StrokeNames, (int)shape.Stroke);
        shape.Clumps = leaves.Int("clumps"u8, shape.Clumps, 0, 400);
        shape.Size = leaves.Number("size"u8, shape.Size, 0.05f, 3);
        shape.SizeVary = leaves.Number("sizeVary"u8, shape.SizeVary, 0, 0.6f);
        shape.Start = leaves.Number("start"u8, shape.Start, 0, 0.95f);
        shape.Spread = leaves.Number("spread"u8, shape.Spread, 0, 1.5f);
        shape.Masses = leaves.Int("masses"u8, shape.Masses, 0, 12);
        shape.Shade = leaves.Number("shade"u8, shape.Shade, 0, 1);
        shape.Facing = leaves.Number("facing"u8, shape.Facing, 0, 1);
        shape.PaintSeed = leaves.Int("paintSeed"u8, shape.PaintSeed, 0, 255);
        shape.Texture = leaves.Text("texture"u8, string.Empty);
        shape.Blossom = leaves.Number("blossom"u8, shape.Blossom, 0, 1);
        if (file.OrderCount == 1 && shape.Clumps > 0)
        {
            leaves.Tell("clumps"u8, "hang on branches, and this plant has none, so it is bare.");
            shape.Clumps = 0;
        }

        leaves.TellUnread();
    }

    private static void ReadTuft(FieldReader tuft, PlantFile file)
    {
        ref TuftShape shape = ref file.Tuft;
        shape.Stroke = (StrokeType)tuft.Word("shape"u8, StrokeNames, (int)shape.Stroke);
        shape.Cards = tuft.Int("cards"u8, shape.Cards, 1, 9);
        shape.Width = tuft.Number("width"u8, shape.Width, 0.05f, 2);
        shape.Lean = tuft.Number("lean"u8, shape.Lean, 0, 60);
        shape.Curve = tuft.Number("curve"u8, shape.Curve, 0, 1);
        shape.Spread = tuft.Number("spread"u8, shape.Spread, 0, 1);
        shape.Heads = tuft.Int("heads"u8, shape.Heads, 0, 9);
        shape.PaintSeed = tuft.Int("paintSeed"u8, shape.PaintSeed, 0, 255);
        tuft.TellUnread();
    }

    // As many numbers as there are, each outside told and held.
    private static void ReadEach(FieldReader fields, ReadOnlySpan<byte> name, Span<float> numbers, float least, float most)
    {
        fields.Numbers(name, numbers);
        bool held = false;
        for (int i = 0; i < numbers.Length; i++)
        {
            float number = Math.Clamp(numbers[i], least, most);
            held |= number != numbers[i];
            numbers[i] = number;
        }

        if (held)
        {
            fields.Tell(name, "has a number outside what it takes, so the nearest it takes is used.");
        }
    }

    private static Vector3 ReadColor(FieldReader fields, ReadOnlySpan<byte> name, Vector3 fallback)
    {
        Vector3 read = fields.Vector(name, fallback);
        Vector3 held = Vector3.Clamp(read, Vector3.Zero, Vector3.One);
        if (held != read)
        {
            fields.Tell(name, "has a number outside 0 to 1, so the nearest inside is used.");
        }

        return held;
    }
}
