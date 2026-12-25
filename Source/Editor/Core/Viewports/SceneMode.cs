using System.Numerics;

using Entity = Straylight.Editor.Game.SceneEntity;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Selection;
using Straylight.Editor.Core.Undo;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// The viewport's mode over the scene: a click drags the gizmo handle or the selected shot key under the mouse, or selects what is
/// there, icons first, then the decals on what is seen; dragging the gizmo moves the whole selection with it, as one undo step. The
/// game view hides gizmos and icons, so it selects what is drawn only.
/// </summary>
public sealed class SceneMode(EditorScene scene, EditorCamera camera, TransformGizmo gizmo, TransformGizmo cameraGizmo, ArmLengthHandle armHandle, EditorIcons icons, SurfacePicker surfaces)
    : IViewportMode
{
    private readonly DecalPicker _decals = new DecalPicker(scene, surfaces);

    /// <summary>The boom's arm turn when the camera's own gizmo began to turn it: the camera's turn is the drag's after it.</summary>
    private Quaternion _armTurn = Quaternion.Identity;

    /// <summary>Whether the viewport shows the world as the game will, without gizmos and icons.</summary>
    public bool IsGameView { get; set; }

    /// <summary>Whether the scene is in Greybox, where a click picks only shapes and sees through the rest.</summary>
    public bool IsGreybox { get; set; }

    private readonly List<Entity> _shapes = new List<Entity>();

    /// <summary>What the view shows under a ray, read once for all the modes that ask.</summary>
    public SurfacePicker Surfaces
    {
        get { return surfaces; }
    }

    public UndoHistory History => scene.History;

    private EditorSelection Selection => scene.Selection;

    public bool Save() => scene.Save();

    /// <summary>
    /// A left click without Alt: starts dragging the gizmo handle under the mouse, or selects what is there; the game view hides
    /// gizmos and icons, so it selects meshes only.
    /// </summary>
    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        EditorScene world = scene;
        if (IsGameView)
        {
            SelectAt(pixel, width, height, true);
            return;
        }

        if (Selection.Selected is { } selected && world.IsAlive(selected))
        {
            Transform end;
            bool armed = ScenePlacement.TryGetArmEnd(world, selected, out end);
            if (armed)
            {
                Vector3 toOrigin = ScenePlacement.GetTowardOrigin(world, selected, end);
                float length = ScenePlacement.GetArmLength(world, selected);
                if (armHandle.BeginDrag(camera, end.Position, toOrigin, length, pixel, width, height))
                {
                    scene.History.BeginGroup("Change arm length of " + selected.Name);
                    return;
                }
            }

            if (armed && cameraGizmo.BeginDrag(camera, end, pixel, width, height))
            {
                Quaternion own = ScenePlacement.GetCameraRotation(world, selected);
                Quaternion undone = Quaternion.Inverse(own);
                _armTurn = end.Rotation * undone;
                scene.History.BeginGroup("Turn camera of " + selected.Name);
                return;
            }

            Transform transform = world.GetWorldTransform(selected);
            bool placed = world.View.IsPlacedByGame(selected.Id);
            if (!placed && gizmo.BeginDrag(camera, transform, pixel, width, height))
            {
                List<Entity> moved = [.. Selection.Entities];
                string verb = gizmo.Mode.ToString();
                scene.History.BeginGroup(DescribeMany(world, verb, moved));
                return;
            }
        }

        SelectAt(pixel, width, height, true);
    }

    /// <summary>
    /// Selects what is under the mouse: an icon first, then a decal, then a mesh, or nothing; the game view has no icons. A decal that is
    /// selected already stays, or with <paramref name="goesOn"/>, as by a click of its own, gives way to what lies beneath it.
    /// </summary>
    public void SelectAt(Vector2 pixel, int width, int height, bool goesOn)
    {
        EditorScene world = scene;
        Entity? picked = null;
        if (IsGreybox)
        {
            CollectShapes();
            string shapeId = scene.View.PickShape(camera, pixel, _shapes);
            Entity? shape = scene.FindById(shapeId);
            Selection.Select(shape);
            return;
        }

        if (!IsGameView)
        {
            icons.Collect(world, Selection.Selected);
            picked = icons.HitTest(camera, pixel, width, height);
        }

        if (picked is null)
        {
            Ray ray = camera.GetRay(pixel, width, height);
            picked = _decals.Pick(in ray, Selection.Selected, goesOn);
        }

        if (picked is null)
        {
            string id = scene.View.Pick(camera, pixel, scene.Entities);
            picked = scene.FindById(id);
        }

        Selection.Select(picked);
    }

    /// <summary>The scene's shapes that are shown: what Greybox picks.</summary>
    private void CollectShapes()
    {
        _shapes.Clear();
        foreach (Entity entity in scene.Entities)
        {
            if (scene.Tools.IsShape(entity) && !scene.IsHidden(entity))
            {
                _shapes.Add(entity);
            }
        }
    }

    public void PointerLeft()
    {
        gizmo.Leave();
        cameraGizmo.Leave();
        armHandle.Leave();
    }

    /// <summary>Drags the gizmo, or finds the handle under the mouse.</summary>
    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        EditorScene world = scene;
        if (Selection.Selected is not { } selected || !world.IsAlive(selected))
        {
            return;
        }

        if (armHandle.IsDragging)
        {
            float length = armHandle.Drag(camera, pixel, width, height);
            ScenePlacement.SetArmLength(world, selected, length);
            return;
        }

        if (cameraGizmo.IsDragging)
        {
            Transform turned = cameraGizmo.Drag(camera, pixel, width, height);
            Quaternion unturned = Quaternion.Inverse(_armTurn);
            Quaternion own = unturned * turned.Rotation;
            ScenePlacement.SetCameraRotation(world, selected, own);
            return;
        }

        if (gizmo.IsDragging)
        {
            Transform before = world.GetWorldTransform(selected);
            Transform dragged = gizmo.Drag(camera, pixel, width, height);
            scene.SetWorldTransform(selected, dragged);
            MoveOthers(world, selected, before, dragged);
            return;
        }

        if (IsGameView)
        {
            return;
        }

        Transform end;
        if (ScenePlacement.TryGetArmEnd(world, selected, out end))
        {
            Vector3 toOrigin = ScenePlacement.GetTowardOrigin(world, selected, end);
            if (armHandle.Hover(camera, end.Position, toOrigin, pixel, width, height))
            {
                cameraGizmo.Leave();
                gizmo.Leave();
                return;
            }

            GizmoAxis turning = cameraGizmo.Hover(camera, end, pixel, width, height);
            if (turning != GizmoAxis.None)
            {
                gizmo.Leave();
                return;
            }
        }

        if (world.View.IsPlacedByGame(selected.Id))
        {
            gizmo.Leave();
            return;
        }

        Transform transform = world.GetWorldTransform(selected);
        gizmo.Hover(camera, transform, pixel, width, height);
    }

    public void Update()
    {
    }

    public bool IsDragging
    {
        get { return gizmo.IsDragging || cameraGizmo.IsDragging || armHandle.IsDragging; }
    }

    public bool CancelDrag()
    {
        if (!IsDragging)
        {
            return false;
        }

        EndDrag();
        scene.History.CancelGroup();
        return true;
    }

    public void PointerReleased()
    {
        if (IsDragging)
        {
            EndDrag();
            scene.History.EndGroup();
        }
    }

    private void EndDrag()
    {
        gizmo.EndDrag();
        cameraGizmo.EndDrag();
        armHandle.EndDrag();
    }

    /// <summary>An undo step's name for a verb on entities: the one entity's name, or how many there are.</summary>
    public static string DescribeMany(EditorScene world, string verb, IReadOnlyList<Entity> entities)
    {
        if (entities.Count == 1 && world.IsAlive(entities[0]))
        {
            return $"{verb} {entities[0].Name}";
        }

        return $"{verb} {entities.Count} entities";
    }

    /// <summary>Moves the rest of the selection with the gizmo's entity: by its move, turned about it and scaled by its scaling.</summary>
    private void MoveOthers(EditorScene world, Entity selected, in Transform before, in Transform after)
    {
        Quaternion turn = after.Rotation * Quaternion.Inverse(before.Rotation);
        Vector3 scaling = Vector3.One;
        if (before.Scale.X != 0 && before.Scale.Y != 0 && before.Scale.Z != 0)
        {
            scaling = after.Scale / before.Scale;
        }

        foreach (Entity other in Selection.Entities)
        {
            if (other == selected || !world.IsAlive(other) || IsUnderSelected(other) || world.View.IsPlacedByGame(other.Id))
            {
                continue;
            }

            Transform transform = world.GetWorldTransform(other);
            Vector3 offset = transform.Position - before.Position;
            Vector3 turned = Vector3.Transform(offset * scaling, turn);
            transform.Position = after.Position + turned;
            transform.Rotation = Quaternion.Normalize(turn * transform.Rotation);
            transform.Scale *= scaling;
            scene.SetWorldTransform(other, transform);
        }
    }

    /// <summary>Whether a selected entity holds it, so it moves with that one and is not moved twice.</summary>
    private bool IsUnderSelected(Entity entity)
    {
        Entity? parent = scene.GetParent(entity);
        while (parent is not null)
        {
            if (Selection.Contains(parent))
            {
                return true;
            }

            parent = scene.GetParent(parent);
        }

        return false;
    }
}
