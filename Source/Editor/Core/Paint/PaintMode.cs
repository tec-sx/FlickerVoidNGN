using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Viewports;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Coats;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// The viewport's mode over the surfaces of all the scene shows: its brushes paint layers on a thing, and lie on whatever of it is seen
/// under the pointer.
/// </summary>
public sealed class PaintMode : ToolMode
{
    private static readonly ToolBrush StartBrush = new ToolBrush(0.6f, 0.4f, 0.5f);

    private readonly BrushRing _ring = new BrushRing();
    private readonly CoatReach _reach = new CoatReach();

    // What wears the thing's paint near the brush, and its triangles there, as the frame drawn has them.
    private readonly List<Entity> _near = new List<Entity>();
    private readonly List<SurfaceTriangle> _triangles = new List<SurfaceTriangle>();

    // What turns the world into the cells of that paint, the length of one, and how deep the brush reaches.
    private Matrix4x4 _toCells;
    private float _cell;
    private float _depth;
    private SurfaceHit _hit;
    private string _problem = string.Empty;

    public PaintMode(EditorScene scene, EditorCamera camera, SceneMode selecting)
        : base(scene, camera, selecting, scene.Tools.Paint, in StartBrush, 0.05f, 20)
    {
        Surfaces = selecting.Surfaces;
        Coats = new CoatDocument(scene);
        Stroke = new CoatStroke(this);
    }

    /// <summary>Raised with why something asked for can't be done, for the view to tell.</summary>
    public event Action<string>? Refused;

    /// <summary>What the view shows under a ray.</summary>
    public SurfacePicker Surfaces { get; }

    /// <summary>The scene's painted layers as documents: whose they are, their files, saved with the scene.</summary>
    public CoatDocument Coats { get; }

    public CoatStroke Stroke { get; }

    /// <summary>What is under the pointer, while the brush is on a surface.</summary>
    public SurfaceHit Hit
    {
        get { return _hit; }
    }

    /// <summary>What a press under the pointer would paint; null for nothing.</summary>
    public SceneEntity? Thing { get; private set; }

    public override string IdleHint
    {
        get { return "Pick a tool on the rail, or click a thing and press Tab to paint it."; }
    }

    public override string Status
    {
        get { return Tool is null ? IdleHint : Tool.Hint; }
    }

    /// <summary>What of that the tool in hand works on a ray meets first: with a brush, what can be painted, and while a stroke is open what it is on.</summary>
    public bool TryFind(in Ray ray, out SurfaceHit hit)
    {
        _problem = string.Empty;
        if (!Surfaces.TryPick(in ray, out hit))
        {
            return false;
        }

        if (Tool is null || !Tool.UsesBrush)
        {
            return true;
        }

        SceneEntity? held = Stroke.Thing;
        if (held is not null)
        {
            Entity entity = Scene.FindShown(held);
            return !entity.IsNone && !hit.IsGround && Coats.Wears(hit.Entity, entity);
        }

        Thing = null;
        if (hit.IsGround)
        {
            _problem = "The ground is painted in Landscape, by its own Paint tool.";
            return false;
        }

        Thing = Coats.FindThing(hit.Entity, out _problem);
        return Thing is not null;
    }

    public override void Draw(OverlayBuilder overlay)
    {
        _triangles.Clear();
        SceneEntity? thing = Stroke.IsOpen ? Stroke.Thing : Thing;
        if (thing is not null && Tool is not null && Tool.UsesBrush && Brush.IsOnSurface)
        {
            CollectNear(thing);
        }

        base.Draw(overlay);
    }

    internal void Refuse(string problem)
    {
        Refused?.Invoke(problem);
    }

    protected override bool TryPick(Ray ray, out Vector3 point, out Vector3 normal)
    {
        point = default;
        normal = Vector3.UnitY;

        // What was changed since the last frame is asked about here before it is drawn.
        Scene.ShowChanges();
        if (!TryFind(in ray, out _hit))
        {
            return false;
        }

        point = _hit.Point;
        normal = _hit.Normal;
        Vector3 toEye = Camera.GetDirectionToEye(point);
        if (Vector3.Dot(normal, toEye) < 0)
        {
            normal = -normal;
        }

        return true;
    }

    protected override void PressedBeside()
    {
        if (_problem.Length > 0)
        {
            Refuse(_problem);
        }
    }

    // The ring runs over what wears the thing's paint, where the brush ends on it, and leaves out what the brush doesn't get straight to.
    protected override void DrawRing(OverlayBuilder overlay, float radius, Vector4 color, float width)
    {
        float depth = _cell + ((_depth - _cell) * radius / Radius);
        _ring.Begin(_hit.Point, _hit.Normal, radius, depth);
        for (int index = 0; index < _triangles.Count; index++)
        {
            SurfaceTriangle triangle = _triangles[index];
            if (triangle.IsSeen)
            {
                _ring.Add(triangle.A, triangle.B, triangle.C, triangle.Normal);
            }
        }

        IReadOnlyList<Vector3> lines = _ring.Lines;
        for (int index = 0; index < lines.Count; index += 2)
        {
            Vector3 middle = (lines[index] + lines[index + 1]) / 2;
            Vector3 cells = Vector3.Transform(middle, _toCells);
            if (_reach.GetDetour(cells) == 0)
            {
                overlay.AddSurfaceLine(lines[index], lines[index + 1], color, width);
            }
        }
    }

    private void CollectNear(SceneEntity thing)
    {
        Entity entity = Scene.FindShown(thing);
        if (entity.IsNone)
        {
            return;
        }

        _toCells = Coats.GetWorldToCells(thing);
        Matrix4x4 toWorld;
        Matrix4x4.Invert(_toCells, out toWorld);
        float cells = CoatDocument.GetScale(in _toCells);
        float radius = Radius * cells;
        _cell = 1 / cells;
        _depth = CoatBrush.GetDepth(radius) * _cell;
        Vector3 centre = Vector3.Transform(_hit.Point, _toCells);
        Vector3 range = new Vector3(CoatReach.GetRange(radius));
        Bounds inCells = new Bounds(centre - range, centre + range);
        Bounds box = inCells.Transform(in toWorld);
        _near.Clear();
        Surfaces.CollectNear(box.Center, box.Extents.Length(), _near);
        for (int index = _near.Count - 1; index >= 0; index--)
        {
            if (!Coats.Wears(_near[index], entity))
            {
                _near.RemoveAt(index);
            }
        }

        Vector4 eye = new Vector4(-Camera.Forward, 0);
        if (Camera.Projection == CameraProjection.Perspective)
        {
            eye = new Vector4(Camera.Position, 1);
        }

        Surfaces.Read(_near);
        for (int index = 0; index < _near.Count; index++)
        {
            Surfaces.CollectTriangles(_near[index], in box, eye, _triangles);
        }

        Matrix4x4 turn = Matrix4x4.Transpose(toWorld);
        Vector3 normal = Vector3.TransformNormal(_hit.Normal, turn);
        _reach.Begin(centre, Vector3.Normalize(normal), radius);
        for (int index = 0; index < _triangles.Count; index++)
        {
            Vector3 a = Vector3.Transform(_triangles[index].A, _toCells);
            Vector3 b = Vector3.Transform(_triangles[index].B, _toCells);
            Vector3 c = Vector3.Transform(_triangles[index].C, _toCells);
            _reach.Add(in a, in b, in c);
        }

        _reach.Finish();
    }
}
