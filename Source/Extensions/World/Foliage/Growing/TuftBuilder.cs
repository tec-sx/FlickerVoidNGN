using System;
using System.Numerics;
using Straylight.Engine.Graphics.Meshes;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Foliage.Plants;

namespace Straylight.Extensions.Foliage.Growing;

/// <summary>
/// Builds a plant without wood: painted cards that stand up from one root and lean out, their normals near upright so a meadow is lit
/// as the ground it grows on. Three levels of detail: all the cards, some wider ones of fewer rows, and two crossed.
/// </summary>
internal static class TuftBuilder
{
    public const int Levels = 3;
    private const float TileMargin = 0.01f;

    /// <summary>Gives how far the tuft reaches from its middle.</summary>
    public static float Build(PlantFile file, int variant, in PlantLook look, PlantMesh mesh)
    {
        mesh.Clear();
        float reach = 0;
        for (int level = 0; level < Levels; level++)
        {
            int cards = CountCards(file.Tuft.Cards, level);
            int rows = Math.Max(2 - level, 1);
            float growth = 1 + 0.3f * level + 0.1f * level * level;
            for (int card = 0; card < cards; card++)
            {
                float far = AddBlades(file, variant, card, cards, rows, growth, mesh);
                reach = MathF.Max(reach, far);
            }

            mesh.EndPart(PlantMesh.Leaf, file.LeafColor, look.Leaf);
            int heads = Math.Min(file.Tuft.Heads, cards);
            for (int card = 0; card < heads; card++)
            {
                AddHead(file, variant, card, cards, growth, mesh);
            }

            mesh.EndPart(PlantMesh.Blossom, file.BlossomColor, look.Blossom);
            mesh.EndLevel();
        }

        return reach;
    }

    public static int CountCards(int cards, int level)
    {
        switch (level)
        {
            case 0:
                return cards;
            case 1:
                return Math.Min(cards, Math.Max((cards + 1) * 3 / 5, 2));
            default:
                return Math.Min(cards, 2);
        }
    }

    private static float AddBlades(PlantFile file, int variant, int card, int cards, int rows, float growth, PlantMesh mesh)
    {
        Vector3 root;
        Vector3 side;
        Vector3 outward;
        float height;
        float phase;
        int tile;
        Place(file, variant, card, cards, out root, out side, out outward, out height, out phase, out tile);
        float half = file.Tuft.Width / 2 * growth;
        float left = (tile & 1) * 0.5f + TileMargin;
        float right = left + 0.5f - 2 * TileMargin;
        float top = (tile >> 1) * 0.5f + TileMargin;
        float bottom = top + 0.5f - 2 * TileMargin;
        float reach = 0;
        int first = mesh.VertexCount;
        for (int row = 0; row <= rows; row++)
        {
            float share = (float)row / rows;
            Vector3 middle = Bend(file, root, outward, height, share);
            Vector3 normal = Vector3.Normalize(new Vector3(0, 1, 0) + outward * 0.35f);
            VertexSway sway = new VertexSway(share, phase, 0, float.Lerp(0.55f, 1, share));
            float v = float.Lerp(bottom, top, share);
            mesh.AddVertex(middle - side * half, normal, new Vector2(left, v), sway);
            mesh.AddVertex(middle + side * half, normal, new Vector2(right, v), sway);
            reach = MathF.Max(reach, new Vector2(middle.X, middle.Z).Length() + half * 0.7f);
        }

        for (int row = 0; row < rows; row++)
        {
            int a = first + row * 2;
            mesh.AddTriangle(a, a + 3, a + 1);
            mesh.AddTriangle(a, a + 2, a + 3);
        }

        return reach;
    }

    // A flower or a seed head at a card's top.
    private static void AddHead(PlantFile file, int variant, int card, int cards, float growth, PlantMesh mesh)
    {
        Vector3 root;
        Vector3 side;
        Vector3 outward;
        float height;
        float phase;
        int tile;
        Place(file, variant, card, cards, out root, out side, out outward, out height, out phase, out tile);
        float half = file.Tuft.Width * 0.32f * growth;
        VertexSway sway = new VertexSway(1, phase, half, 1);
        half = sway.Half / 255f * VertexSway.MostHalf;
        Vector3 center = Bend(file, root, outward, height, 0.85f) + new Vector3(0, 0.3f * half, 0);
        Vector3 normal = Vector3.Normalize(new Vector3(0, 1, 0) + outward * 0.35f);
        Vector3 across = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, normal));
        PlantMesher.AddCard(center, across * half, Vector3.Cross(normal, across) * half, normal, tile & 1, sway, mesh);
    }

    private static void Place(PlantFile file, int variant, int card, int cards, out Vector3 root, out Vector3 side, out Vector3 outward, out float height, out float phase, out int tile)
    {
        SeededRandom random = new SeededRandom((ulong)(uint)file.Seed * 0x9E3779B97F4A7C15 + (ulong)variant * 0xD1B54A32D192ED03 + (ulong)card * 0x94D049BB133111EB);
        float bearing = card * MathF.PI / cards + 0.3f * random.NextSingle();
        if ((card & 1) == 1)
        {
            bearing += MathF.PI;
        }

        outward = new Vector3(MathF.Cos(bearing), 0, MathF.Sin(bearing));
        side = new Vector3(-outward.Z, 0, outward.X);
        root = outward * (file.Tuft.Spread * random.NextSingle()) + side * (file.Tuft.Spread * (random.NextSingle() - 0.5f));
        height = file.Height * (0.75f + 0.25f * random.NextSingle());
        phase = random.NextSingle();
        tile = random.Next(0, 4);
    }

    private static Vector3 Bend(PlantFile file, Vector3 root, Vector3 outward, float height, float share)
    {
        float lean = float.DegreesToRadians(file.Tuft.Lean);
        Vector3 up = Vector3.Normalize(Vector3.UnitY * MathF.Cos(lean) + outward * MathF.Sin(lean));
        float over = file.Tuft.Curve * 0.35f * height * share * share;
        return root + up * (height * share) + outward * over - new Vector3(0, 0.02f * height, 0);
    }
}
