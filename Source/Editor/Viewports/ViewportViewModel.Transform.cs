using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Gizmos;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Meshes;
using Straylight.Editor.Core.Overlays;
using Straylight.Engine.Services.Mathematics;
using Straylight.Framework.Entities;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>How far each way, in pixels at the pivot, a locked axis's line reaches.</summary>
    private const float AxisGuidePixels = 4000;

    private const float GuideWidth = 1.5f;

    private static readonly Vector4 GuideX = new Vector4(0.9f, 0.15f, 0.15f, 1);
    private static readonly Vector4 GuideY = new Vector4(0.3f, 0.85f, 0.2f, 1);
    private static readonly Vector4 GuideZ = new Vector4(0.15f, 0.35f, 1, 1);
    private static readonly Vector4 GuideMouse = new Vector4(0.9f, 0.9f, 0.9f, 0.8f);

    private readonly List<Entity> _transformed = new List<Entity>();
    private readonly List<Transform> _transformStarts = new List<Transform>();
    private ModalTransform? _transform;
    private MeshMode? _transformMesh;
    private string _statusBeforeTransform = string.Empty;
    private Vector2 _pointer;
    private bool _pointerSeen;
    private int _pointerWidth;
    private int _pointerHeight;
    private ChordModifiers _held;

    /// <summary>Whether G, R or S is moving the selection with the mouse, until a click or Enter keeps it, a right click or Escape cancels it.</summary>
    public bool IsTransforming
    {
        get { return _transform is not null; }
    }

    /// <summary>The held Ctrl, Shift and Alt, as each key and mouse event tells them: Ctrl turns snapping over, Shift slows a transform.</summary>
    public void HoldModifiers(ChordModifiers held)
    {
        if (held == _held)
        {
            return;
        }

        _held = held;
        Landscape.HoldModifiers(held);
        Paint.HoldModifiers(held);
        if (_transform is not null)
        {
            UpdateTransform(_transform.Mouse);
        }
    }

    /// <summary>
    /// Starts Blender's G, R or S on the selection from where the mouse is: an entered solid's selected points, else the selected
    /// entities but those a selected one holds and those the game places, about their middle. False when there is nothing to move.
    /// </summary>
    public bool BeginTransform(GizmoMode mode)
    {
        if (_transform is not null || IsPlaying || IsCreating || Gizmo.IsDragging || _pointerWidth <= 0 || _pointerHeight <= 0)
        {
            return false;
        }

        Vector2 mouse = _pointer;
        if (!_pointerSeen)
        {
            mouse = new Vector2(_pointerWidth / 2f, _pointerHeight / 2f);
        }

        string verb = mode.ToString();
        Vector3 pivot;
        Quaternion local;
        MeshMode? mesh = Mesh;
        if (mesh is not null)
        {
            if (!mesh.BeginTransform(verb, out pivot, out local))
            {
                return false;
            }

            _transformMesh = mesh;
        }
        else if (!BeginEntityTransform(verb, out pivot, out local))
        {
            return false;
        }

        _statusBeforeTransform = Status;
        _transform = new ModalTransform(Camera, _pointerWidth, _pointerHeight, pivot, local, IsLocalSpace, mode, mouse);
        OnPropertyChanged(nameof(IsTransforming));
        UpdateTransform(mouse);
        return true;
    }

    /// <summary>Keeps what G, R or S did, as one undo step.</summary>
    public void ConfirmTransform()
    {
        EndTransform(true);
    }

    /// <summary>Puts back what G, R or S moved and records nothing.</summary>
    public void CancelTransform()
    {
        EndTransform(false);
    }

    /// <summary>
    /// A key while G, R or S runs, as in Blender: X, Y or Z locks an axis (Shift its plane), C frees it, G, R or S switches to that
    /// mode from the start, numbers set the amount, Enter keeps, Escape cancels; every other key waits.
    /// </summary>
    private bool PressTransformKey(ModalTransform transform, ViewportKey key, ChordModifiers modifiers)
    {
        bool shift = (modifiers & ChordModifiers.Shift) != 0;
        bool plain = (modifiers & (ChordModifiers.Ctrl | ChordModifiers.Alt)) == 0;
        switch (key)
        {
            case ViewportKey.Escape:
                CancelTransform();
                return true;
            case ViewportKey.Enter:
                ConfirmTransform();
                return true;
            case ViewportKey.X:
                transform.PressAxis(0, shift);
                break;
            case ViewportKey.Y:
                transform.PressAxis(1, shift);
                break;
            case ViewportKey.Z:
                transform.PressAxis(2, shift);
                break;
            case ViewportKey.C:
                transform.ClearAxes();
                break;
            case ViewportKey.G:
                SwitchTransform(transform, GizmoMode.Move, plain);
                break;
            case ViewportKey.R:
                SwitchTransform(transform, GizmoMode.Rotate, plain);
                break;
            case ViewportKey.S:
                SwitchTransform(transform, GizmoMode.Scale, plain);
                break;
            default:
                if (!transform.TypeKey(key))
                {
                    return true;
                }

                break;
        }

        UpdateTransform(transform.Mouse);
        return true;
    }

    private static void SwitchTransform(ModalTransform transform, GizmoMode mode, bool plain)
    {
        if (plain && transform.Mode != mode)
        {
            transform.SetMode(mode);
        }
    }

    /// <summary>The mouse moved while G, R or S runs: the change follows it, snapping as the snap buttons say, turned over by Ctrl.</summary>
    private void UpdateTransform(Vector2 mouse)
    {
        ModalTransform? transform = _transform;
        if (transform is null)
        {
            return;
        }

        bool ctrl = (_held & ChordModifiers.Ctrl) != 0;
        bool shift = (_held & ChordModifiers.Shift) != 0;
        GizmoSnap snap = GetSnap(transform.Mode);
        bool snapping = snap.IsOn != ctrl;
        transform.SetSnap(snapping, Gizmo.MoveSnap.Step, Gizmo.RotateSnap.Step, Gizmo.ScaleSnap.Step);
        transform.MoveMouse(mouse, shift);
        ApplyTransform(transform);
        Status = transform.Describe();
    }

    private GizmoSnap GetSnap(GizmoMode mode)
    {
        if (mode == GizmoMode.Rotate)
        {
            return Gizmo.RotateSnap;
        }

        if (mode == GizmoMode.Scale)
        {
            return Gizmo.ScaleSnap;
        }

        return Gizmo.MoveSnap;
    }

    private void ApplyTransform(ModalTransform transform)
    {
        MeshMode? mesh = _transformMesh;
        if (mesh is not null)
        {
            Quaternion basis = transform.Basis;
            Matrix4x4 change = transform.GetChange(basis);
            mesh.TransformSelection(change);
            return;
        }

        for (int index = 0; index < _transformed.Count; index++)
        {
            Entity entity = _transformed[index];
            if (!Scene.IsAlive(entity))
            {
                continue;
            }

            Transform start = _transformStarts[index];
            Quaternion basis = Quaternion.Identity;
            if (transform.IsLocal)
            {
                basis = start.Rotation;
            }

            Transform moved = transform.Apply(start, basis);
            Scene.SetWorldTransform(entity, moved);
        }
    }

    /// <summary>The entities G, R or S moves, their places, middle and the active one's turn; false when none can move.</summary>
    private bool BeginEntityTransform(string verb, out Vector3 pivot, out Quaternion local)
    {
        pivot = Vector3.Zero;
        local = Quaternion.Identity;
        _transformed.Clear();
        _transformStarts.Clear();
        HashSet<Entity> chosen = new HashSet<Entity>();
        foreach (Entity entity in Selection.Entities)
        {
            if (Scene.IsAlive(entity))
            {
                chosen.Add(entity);
            }
        }

        Vector3 sum = Vector3.Zero;
        foreach (Entity entity in chosen)
        {
            if (IsNestedUnderAny(entity, chosen) || Scene.View.IsPlacedByGame(entity.Id))
            {
                continue;
            }

            Transform start = Scene.GetWorldTransform(entity);
            _transformed.Add(entity);
            _transformStarts.Add(start);
            sum += start.Position;
            if (entity == Selection.Selected)
            {
                local = start.Rotation;
            }
        }

        if (_transformed.Count == 0)
        {
            return false;
        }

        if (Selection.Selected is null || !chosen.Contains(Selection.Selected))
        {
            local = _transformStarts[0].Rotation;
        }

        pivot = sum / _transformed.Count;
        string name = DescribeMany(verb, _transformed);
        Scene.History.BeginGroup(name);
        return true;
    }

    private void EndTransform(bool keep)
    {
        if (_transform is null)
        {
            return;
        }

        _transform = null;
        MeshMode? mesh = _transformMesh;
        _transformMesh = null;
        if (mesh is not null)
        {
            mesh.EndTransform(keep);
        }
        else if (keep)
        {
            Scene.History.EndGroup();
        }
        else
        {
            Scene.History.CancelGroup();
        }

        _transformed.Clear();
        _transformStarts.Clear();
        Status = _statusBeforeTransform;
        OnPropertyChanged(nameof(IsTransforming));
    }

    /// <summary>Notes the mouse and the viewport's size, which G, R and S start from; true when a running one took the move.</summary>
    private bool MoveTransform(Vector2 pixel, int width, int height)
    {
        _pointer = pixel;
        _pointerSeen = true;
        _pointerWidth = width;
        _pointerHeight = height;
        if (_transform is null)
        {
            return false;
        }

        UpdateTransform(pixel);
        return true;
    }

    /// <summary>The locked axes as long lines through the pivot, and for a turn or a scale a dashed line from the pivot to the mouse.</summary>
    private void DrawTransform(OverlayBuilder overlay, int viewportHeight)
    {
        ModalTransform? transform = _transform;
        if (transform is null)
        {
            return;
        }

        Vector3 pivot = transform.Pivot;
        float perPixel = Camera.WorldUnitsPerPixel(pivot, viewportHeight);
        float reach = perPixel * AxisGuidePixels;
        for (int axis = 0; axis < 3; axis++)
        {
            if ((transform.Axes & (1 << axis)) == 0)
            {
                continue;
            }

            Vector3 direction = transform.GetAxis(axis);
            Vector3 from = pivot - (direction * reach);
            Vector3 to = pivot + (direction * reach);
            Vector4 color = GetGuideColor(axis);
            overlay.AddLine(from, to, color, GuideWidth);
        }

        if (transform.Mode == GizmoMode.Move)
        {
            return;
        }

        Ray ray = Camera.GetRay(transform.Mouse, _pointerWidth, _pointerHeight);
        Vector3 facing = Camera.Forward;
        Vector3 mouse;
        if (ray.IntersectPlane(pivot, facing, out mouse))
        {
            overlay.AddDashedLine(pivot, mouse, GuideMouse, GuideWidth);
        }
    }

    private static Vector4 GetGuideColor(int axis)
    {
        if (axis == 0)
        {
            return GuideX;
        }

        if (axis == 1)
        {
            return GuideY;
        }

        return GuideZ;
    }
}
