using System;
using System.Collections.Generic;
using System.Numerics;

namespace Straylight.Editor.Core.Acts;

/// <summary>A piece of a level put on an act's stage to try its versions on: a wall to lean on, a table to stand beside, a step under a mark.</summary>
public sealed class ActPiece
{
    /// <summary>The middle of the foot of each of its boxes from its own place, then the box's size.</summary>
    internal readonly Vector3[] Boxes;

    internal Vector3 Place;

    private ActPiece(string name, Vector3 place, Vector3[] boxes)
    {
        Name = name;
        Place = place;
        Boxes = boxes;
        Low = new Vector3(float.PositiveInfinity);
        High = new Vector3(float.NegativeInfinity);
        for (int i = 0; i < boxes.Length; i += 2)
        {
            Vector3 size = boxes[i + 1];
            Vector3 half = new Vector3(size.X / 2, 0, size.Z / 2);
            Low = Vector3.Min(Low, boxes[i] - half);
            High = Vector3.Max(High, boxes[i] + half + new Vector3(0, size.Y, 0));
        }
    }

    public string Name { get; }

    /// <summary>Whether it stands on the stage.</summary>
    public bool IsThere { get; internal set; }

    /// <summary>The box about all of it, from its place.</summary>
    internal Vector3 Low { get; }

    internal Vector3 High { get; }

    internal static IReadOnlyList<ActPiece> MakeAll()
    {
        return new ActPiece[]
        {
            new ActPiece("Wall", new Vector3(0, 0, -1.1f), new Vector3[]
            {
                Vector3.Zero, new Vector3(2.4f, 2.2f, 0.16f),
            }),
            new ActPiece("Table", new Vector3(1.3f, 0, 0), new Vector3[]
            {
                new Vector3(0, 0.7f, 0), new Vector3(1.2f, 0.05f, 0.7f),
                new Vector3(-0.52f, 0, 0), new Vector3(0.05f, 0.7f, 0.6f),
                new Vector3(0.52f, 0, 0), new Vector3(0.05f, 0.7f, 0.6f),
            }),
            new ActPiece("Step", new Vector3(0, 0, -1.1f), new Vector3[]
            {
                Vector3.Zero, new Vector3(2.4f, 0.3f, 1.6f),
            }),
        };
    }
}
