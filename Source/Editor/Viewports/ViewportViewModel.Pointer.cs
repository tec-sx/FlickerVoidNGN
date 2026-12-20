using System.Numerics;

using Straylight.Editor.Core.Architect;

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

        if (PressJoint(pixel, width, height))
        {
            return;
        }

        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>A left click: in an entered solid Shift adds to the selection and Ctrl selects the loop through what is hit; in a building Shift adds walls.</summary>
    public void PointerPressed(Vector2 pixel, int width, int height, bool additive, bool loop)
    {
        if (_transform is not null)
        {
            ConfirmTransform();
            return;
        }

        if (PressJoint(pixel, width, height) || PressMesh(pixel, width, height, additive, loop))
        {
            return;
        }

        ArchitectMode? architect = Architect;
        if (architect is not null)
        {
            architect.PointerPressed(pixel, width, height, additive);
            return;
        }

        Mode.PointerPressed(pixel, width, height);
    }

    /// <summary>A double click enters the shape under the mouse in place, else selects what is there; in an entered solid it selects a loop.</summary>
    public void DoubleClicked(Vector2 pixel, int width, int height, bool additive)
    {
        if (_transform is not null)
        {
            ConfirmTransform();
            return;
        }

        if (IsCreating)
        {
            return;
        }

        if (Mesh is null && DoubleClickArchitect(pixel, width, height))
        {
            return;
        }

        DoubleClickMesh(pixel, width, height, additive);
    }

    /// <summary>Selects what is under the mouse in the scene: an icon first, then a mesh, or nothing; the game view has no icons.</summary>
    public void SelectAt(Vector2 pixel, int width, int height) => SceneMode.SelectAt(pixel, width, height);

    public void PointerMoved(Vector2 pixel, int width, int height)
    {
        if (MoveTransform(pixel, width, height))
        {
            return;
        }

        MeshTools.Point(pixel, width, height);
        HoverCharacter(pixel, width, height);
        Mode.PointerMoved(pixel, width, height);
    }

    public void PointerLeft()
    {
        UnhoverCharacter();
        Mode.PointerLeft();
    }

    public void PointerReleased()
    {
        MeshTools.Release();
        Mode.PointerReleased();
    }
}
