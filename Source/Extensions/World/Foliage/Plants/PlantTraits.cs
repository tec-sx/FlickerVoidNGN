using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;

namespace Straylight.Extensions.Foliage.Plants;

/// <summary>What the eye sees of a plant, read from a file's text with the numbers it leaves to its habit, for an editor of it.</summary>
public struct PlantTraits
{
    /// <summary>The leaf clumps and blades of the closest plants there are.</summary>
    public const int MostClumps = 400;
    public const int MostBlades = 9;

    public PlantHabitType Habit;
    public int Seed;
    public int Variants;

    /// <summary>Metres from the ground to its top.</summary>
    public float Height;

    /// <summary>It is a tuft of blades, without wood.</summary>
    public bool IsTuft;

    /// <summary>The share of the height the limbs reach out, and what each order of branches has of the one before; a tuft's width in metres alone.</summary>
    public float[] Lengths;

    /// <summary>The clumps of leaves on it, or a tuft's blades.</summary>
    public int Leaves;

    /// <summary>A clump's side in metres.</summary>
    public float LeafSize;

    /// <summary>How many clumps in a hundred are blossom, or a tuft's heads.</summary>
    public float Blossom;
    public Vector3 LeafColor;
    public Vector3 BlossomColor;
    public Vector3 BarkColor;
    public string LeafMaterial;

    public static PlantTraits Read(string text, List<string> problems)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        using JsonDocument document = JsonDocument.Parse(text, options);
        PlantFile file = PlantFileReader.Read(document.RootElement, "The plant", problems);
        PlantTraits traits = new PlantTraits();
        traits.Habit = file.Habit;
        traits.Seed = file.Seed;
        traits.Variants = file.Variants;
        traits.Height = file.Height;
        traits.IsTuft = file.IsTuft;
        traits.LeafColor = file.LeafColor;
        traits.BlossomColor = file.BlossomColor;
        traits.BarkColor = file.BarkColor;
        traits.LeafMaterial = file.LeafMaterial;
        if (file.IsTuft)
        {
            traits.Lengths = new float[] { file.Tuft.Width };
            traits.Leaves = file.Tuft.Cards;
            traits.Blossom = file.Tuft.Heads;
            return traits;
        }

        traits.Lengths = new float[Math.Max(file.OrderCount - 1, 0)];
        for (int i = 0; i < traits.Lengths.Length; i++)
        {
            traits.Lengths[i] = file.Orders[i + 1].Length;
        }

        traits.Leaves = file.Leaves.Clumps;
        traits.LeafSize = file.Leaves.Size;
        traits.Blossom = file.Leaves.Blossom;
        return traits;
    }
}
