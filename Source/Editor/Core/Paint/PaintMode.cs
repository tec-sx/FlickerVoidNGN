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

    // What wears the thing's paint near the brush, as the frame drawn has it.
    private readonly List<Entity> _near = new List<Entity>();
    private SurfaceHit _hit;
    private string _problem = string.Empty;

    public PaintMode(EditorScene scene, EditorCamera camera, SceneMode selecting)
        : base(scene, camera, selecting, scene.Tools.Paint, in StartBrush, 0.05f, 20)
    {
        Surfaces = new SurfacePicker(scene);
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
            Entity entity = Coats.FindEntity(held);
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
        _near.Clear();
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

    // The ring runs over what wears the thing's paint, where the brush ends on it.
    protected override void DrawRing(OverlayBuilder overlay, float radius, Vector4 color, float width)
    {
        Vector4 eye = new Vector4(-Camera.Forward, 0);
        if (Camera.Projection == CameraProjection.Perspective)
        {
            eye = new Vector4(Camera.Position, 1);
        }

        float depth = FindDepth(radius);
        _ring.Begin(_hit.Point, _hit.Normal, radius, depth);
        for (int index = 0; index < _near.Count; index++)
        {
            Surfaces.AddRing(_ring, _near[index], eye);
        }

        IReadOnlyList<Vector3> lines = _ring.Lines;
        for (int index = 0; index < lines.Count; index += 2)
        {
            overlay.AddLine(lines[index], lines[index + 1], color, width);
        }
    }

    private void CollectNear(SceneEntity thing)
    {
        Entity entity = Coats.FindEntity(thing);
        if (entity.IsNone)
        {
            return;
        }

        float reach = MathF.Max(Radius, FindDepth(Radius));
        Surfaces.CollectNear(_hit.Point, reach, _near);
        for (int index = _near.Count - 1; index >= 0; index--)
        {
            if (!Coats.Wears(_near[index], entity))
            {
                _near.RemoveAt(index);
            }
        }

        Surfaces.Read(_near);
    }

    // How deep a brush reaches into the thing, which the paint's cells tell.
    private float FindDepth(float radius)
    {
        SceneEntity? thing = Stroke.IsOpen ? Stroke.Thing : Thing;
        float cells = Coats.GetCells(thing!);
        return CoatBrush.GetDepth(radius * cells) / cells;
    }
}
