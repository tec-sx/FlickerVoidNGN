using System.Numerics;
using Straylight.Extensions.Architect.Making;

namespace Straylight.Extensions.Architect.Tests;

/// <summary>An overlay of rectangles, each on its layer.</summary>
public sealed class PlanOverlayTestsBuilder
{
    public PlanOverlay Overlay { get; } = new PlanOverlay();

    public List<Vector2> Points { get; } = new List<Vector2>();

    public List<int> Sizes { get; } = new List<int>();

    public PlanOverlayTestsBuilder With(int layer, float minX, float minZ, float maxX, float maxZ)
    {
        Vector2[] loop = new Vector2[] { new Vector2(minX, minZ), new Vector2(maxX, minZ), new Vector2(maxX, maxZ), new Vector2(minX, maxZ) };
        Overlay.AddLoop(loop, layer);
        return this;
    }

    public PlanOverlay Build()
    {
        Overlay.Build();
        return Overlay;
    }

    /// <summary>The faces' areas in all that have exactly the layers.</summary>
    public float GetArea(uint layers)
    {
        float sum = 0;
        for (int i = 0; i < Overlay.FaceCount; i++)
        {
            if (Overlay.GetLayers(i) == layers)
            {
                sum += PlanGeometry.SignedArea(Overlay.GetFace(i)) / 2;
            }
        }

        return sum;
    }
}
