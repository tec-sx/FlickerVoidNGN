using System.Numerics;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Meshes;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>A left click without Alt, which the open mode takes; while G, R or S runs it keeps what it did.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height)
    {
        if (_transform is not null)
        {
            ConfirmTransform();
            return;
        }

        if (PressJoint(pixel, width, height) || PressSight(pixel, width, height))
        {
            return;
        }

        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>A left click: in an entered solid Shift adds to the selection and Ctrl selects the shortest path to what is hit; in a building Shift adds walls.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height, bool additive, bool path)
    {
        if (_transform is not null)
        {
            ConfirmTransform();
            return;
        }

        if (PressJoint(pixel, width, height) || PressMesh(pixel, width, height, additive, path))
        {
            return;
        }

        ArchitectMode? architect = Architect;
        if (architect is not null)
        {
            architect.PointerPressed(pixel, width, height, additive);
            return;
        }

        if (PressSight(pixel, width, height))
        {
            return;
        }

        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>
    /// A left click with Alt held and the mouse not moved, which a drag would have turned into an orbit: in an entered solid it selects
    /// the loop through the edge under the mouse, or with Ctrl the ring, Shift adding it, as Blender's Alt+click and Ctrl+Alt+click.
    /// </summary>
    public void AltClicked(Vector2 pixel, int width, int height, bool additive, bool ring)
    {
        MeshMode? mesh = Mesh;
        if (mesh is null || _transform is not null || MeshTools.IsDragging)
        {
            return;
        }

        mesh.SelectLoopAt(pixel, width, height, additive, ring);
    }

    /// <summary>A double click enters the shape under the mouse in place, else selects what is there; in an entered solid it selects a loop.</summary>
    public void DoubleClicked(Vector2 pixel, int width, int height, bool additive)
    {
        if (_transform is not null)
        {
            ConfirmTransform();
            return;
        }

        // A creation takes the second of two quick clicks as the first: a door tried is shut as fast as it was opened.
        if (IsCreating)
        {
            Mode.PointerPressed(pixel, width, height);
            return;
        }

        if (Mesh is null && DoubleClickArchitect(pixel, width, height))
        {
            return;
        }

        DoubleClickMesh(pixel, width, height, additive);
    }

    /// <summary>Selects what is under the mouse in the scene: an icon first, then a decal, then a mesh, or nothing; the game view has no icons.</summary>
    public void SelectAt(Vector2 pixel, int width, int height)
    {
        SceneMode.SelectAt(pixel, width, height, false);
    }

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (MoveTransform(pixel, width, height))
        {
            return;
        }

        MeshTools.Point(pixel, width, height);
        HoverCharacter(pixel, width, height);
        if (MoveSight(pixel, width, height))
        {
            return;
        }

        Mode.PointerMoved(pixel, width, height);
    }

    public void PointerLeft()
    {
        UnhoverCharacter();
        SightHandles.Leave();
        Notice.Leave();
        Mode.PointerLeft();
    }

    public void PointerReleased()
    {
        MeshTools.Release();
        ReleaseSight();
        Mode.PointerReleased();
    }
}
