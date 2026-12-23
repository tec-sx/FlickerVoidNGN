using System;
using Straylight.Framework;
using Straylight.Framework.Navigation.Ground;

namespace Straylight.Extensions.Water.Bodies;

/// <summary>Tells the paths where the ground lies under water, as two kinds of it: one waded through and one that is too deep for that.</summary>
internal sealed class WaterGround
{
    /// <summary>Below the first water is plain ground; below the second there is no standing.</summary>
    public const float ShallowDepth = 0.3f;
    public const float DeepDepth = 1.1f;

    public const string ShallowName = "Water.Shallow";
    public const string DeepName = "Water.Deep";

    private const float ShallowCost = 3;
    private const float DeepCost = 8;
    private const float RiverCell = 0.5f;
    private const int MostRiverCells = 1024;

    private readonly NavigationAreas _areas;

    public WaterGround(Game game)
    {
        _areas = game.Navigation.Areas;
        Shallow = _areas.Register(game.Tags.Declare(ShallowName), ShallowCost);
        Deep = _areas.Register(game.Tags.Declare(DeepName), DeepCost);
    }

    public byte Shallow { get; }

    public byte Deep { get; }

    public void Cover(WaterBody body)
    {
        NavigationCover cover = new NavigationCover();
        cover.ShallowDepth = ShallowDepth;
        cover.ShallowKind = Shallow;
        cover.DeepDepth = DeepDepth;
        cover.DeepKind = Deep;
        cover.X = body.Box.Min.X;
        cover.Z = body.Box.Min.Z;
        float[] heights;
        if (body.Course is not null)
        {
            heights = CoverRiver(body, ref cover);
        }
        else if (body.Shape.Type == WaterShapeType.Sea)
        {
            cover.Cell = body.Shape.Shore;
            cover.Width = 1;
            cover.Depth = 1;
            heights = new float[] { body.Level };
        }
        else
        {
            WaterGrid grid = body.Grid!;
            cover.Cell = grid.Cell;
            cover.Width = grid.Columns;
            cover.Depth = grid.Rows;
            heights = new float[grid.Columns * grid.Rows];
            for (int i = 0; i < heights.Length; i++)
            {
                heights[i] = body.Bed!.Depths[i] > 0 ? body.Level : NavigationAreas.NoCover;
            }
        }

        _areas.Set(body.Entity, in cover, heights);
    }

    public void Uncover(WaterBody body)
    {
        _areas.Remove(body.Entity);
    }

    private static float[] CoverRiver(WaterBody body, ref NavigationCover cover)
    {
        float width = body.Box.Max.X - body.Box.Min.X;
        float depth = body.Box.Max.Z - body.Box.Min.Z;
        cover.Cell = MathF.Max(RiverCell, MathF.Max(width, depth) / MostRiverCells);
        cover.Width = (int)MathF.Ceiling(width / cover.Cell);
        cover.Depth = (int)MathF.Ceiling(depth / cover.Cell);
        float[] heights = new float[cover.Width * cover.Depth];
        for (int i = 0; i < heights.Length; i++)
        {
            float x = cover.X + (((i % cover.Width) + 0.5f) * cover.Cell);
            float z = cover.Z + (((i / cover.Width) + 0.5f) * cover.Cell);
            WaterPlace place;
            bool wet = WaterQuery.TryFind(body, x, z, out place) && place.Depth > 0;
            heights[i] = wet ? place.Height : NavigationAreas.NoCover;
        }

        return heights;
    }
}
