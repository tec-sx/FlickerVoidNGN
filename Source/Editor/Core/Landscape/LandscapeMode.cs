using System;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Viewports;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Terrain;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Editor.Core.Landscape;

/// <summary>The viewport's mode over the ground, its water and its plants, whose brush lies on the ground under the pointer.</summary>
public sealed class LandscapeMode : ToolMode
{
    private const int RingPoints = 64;

    private static readonly ToolBrush StartBrush = new ToolBrush(6, 0.5f, 0.6f);

    private readonly Vector3[] _ring = new Vector3[RingPoints];

    public LandscapeMode(EditorScene scene, EditorCamera camera, SceneMode selecting)
        : base(scene, camera, selecting, scene.Tools.Landscape, in StartBrush, 0.25f, 256)
    {
        Ground = new TerrainDocument(scene);
        Plants = new FoliageDocument(scene);
    }

    /// <summary>The scene's ground as a document: made, changed and saved here, and kept through the scene's loads.</summary>
    public TerrainDocument Ground { get; }

    /// <summary>The scene's painted plants as a document.</summary>
    public FoliageDocument Plants { get; }

    /// <summary>Whether the borders of the ground's tiles lie over it.</summary>
    public bool ShowsTiles { get; set; }

    public override string IdleHint
    {
        get { return "Pick a tool on the rail, or click a road, a river or plants and press Tab to edit them."; }
    }

    /// <summary>
    /// The ground under a ray: the terrain's own final heights, exact while its bodies still wait, or a body that stands still, a floor
    /// or a rock, where that is nearer.
    /// </summary>
    public bool TryPickGround(Ray ray, out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.UnitY;
        float nearest = float.MaxValue;
        TerrainTable? terrain = Ground.Table;
        if (terrain is not null && terrain.Raycast(in ray, EditorCamera.FarPlane, out point, out normal))
        {
            nearest = Vector3.Distance(ray.Origin, point);
        }

        LayerMask still = LayerMask.Of(PhysicsLayerType.Static);
        RayHit hit;
        if (!Scene.Game.Physics.Raycast(in ray, EditorCamera.FarPlane, still, out hit) || hit.Distance >= nearest)
        {
            return nearest < float.MaxValue;
        }

        if (terrain is not null && terrain.IsTile(hit.Entity))
        {
            return nearest < float.MaxValue;
        }

        point = hit.Point;
        normal = hit.Normal;
        return true;
    }

    /// <summary>The height of the ground at a place, for marks draped on it; the given one where there is none.</summary>
    public float GetHeight(float x, float z, float otherwise)
    {
        TerrainTable? terrain = Ground.Table;
        float height;
        if (terrain is not null && terrain.TryGetHeight(x, z, out height))
        {
            return height;
        }

        return otherwise;
    }

    public override void Draw(OverlayBuilder overlay)
    {
        TerrainTable? table = Ground.Table;
        if (ShowsTiles && table is not null)
        {
            LandscapeMarks.AddTiles(overlay, this, table, Camera.Pivot);
        }

        base.Draw(overlay);
    }

    protected override bool TryPick(Ray ray, out Vector3 point, out Vector3 normal)
    {
        return TryPickGround(ray, out point, out normal);
    }

    protected override void DrawRing(OverlayBuilder overlay, float radius, Vector4 color, float width)
    {
        ToolBrush brush = Brush;
        for (int i = 0; i < RingPoints; i++)
        {
            float angle = MathF.Tau * i / RingPoints;
            float x = brush.Point.X + (MathF.Cos(angle) * radius);
            float z = brush.Point.Z + (MathF.Sin(angle) * radius);
            float y = GetHeight(x, z, brush.Point.Y);
            _ring[i] = new Vector3(x, y, z);
        }

        overlay.AddLoop(_ring, color, width);
    }
}
