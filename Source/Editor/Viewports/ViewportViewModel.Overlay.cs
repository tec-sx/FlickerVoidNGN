using System.Numerics;

using Entity = Straylight.Editor.Game.SceneEntity;

using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Engine.Services.SLMath;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    /// <summary>How strongly Greybox draws the icons of lights, cameras and the rest, which it never picks.</summary>
    private const float GreyboxIconAlpha = 0.3f;

    /// <summary>Fills the overlay with this frame's icons, the selection's outline or reach, and the gizmo.</summary>
    public void BuildOverlay(OverlayBuilder overlay, int viewportHeight)
    {
        overlay.Begin(Camera, viewportHeight);
        if (IsGameView || Scene.View.IsPlaying)
        {
            return;
        }

        if (Creator is { } creator)
        {
            DrawCharacter(overlay, creator);
            return;
        }

        if (DrawMesh(overlay, viewportHeight))
        {
            return;
        }

        EditorScene world = Scene;
        Icons.Collect(world, Selection.Selected);
        foreach (IconInstance icon in Icons.Icons)
        {
            Vector4 color = icon.Color;
            if (_greybox)
            {
                color.W = color.W * GreyboxIconAlpha;
            }

            overlay.AddIcon(icon.Position, icon.Icon, color);
        }

        if (!_greybox)
        {
            DrawMusicAreas(overlay);
        }

        foreach (Entity entity in Selection.Entities)
        {
            if (world.IsAlive(entity))
            {
                Transform shown = GetShownTransform(world, entity);
                DrawSelection(overlay, world, entity, shown);
                DrawBoom(overlay, world, entity);
            }
        }

        if (Selection.Selected is not { } selected || !world.IsAlive(selected))
        {
            return;
        }

        Transform transform = world.GetWorldTransform(selected);
        Gizmo.Draw(overlay, Camera, transform, viewportHeight);
        Transform end;
        if (ScenePlacement.TryGetArmEnd(world, selected, out end))
        {
            CameraGizmo.Draw(overlay, Camera, end, viewportHeight);
            Vector3 toOrigin = ScenePlacement.GetTowardOrigin(world, selected, end);
            ArmHandle.Draw(overlay, Camera, end.Position, toOrigin, viewportHeight);
        }
    }

    /// <summary>The selected camera, shown live in the viewport's corner while editing, as the old editor did; empty for none.</summary>
    public string GetPreviewId()
    {
        if (IsGameView || IsPlaying || Creator is not null || Selection.Selected is not { } selected)
        {
            return string.Empty;
        }

        EditorScene world = Scene;
        if (!world.IsAlive(selected) || !world.HasComponent(selected, "camera"))
        {
            return string.Empty;
        }

        return selected.Id;
    }

    private static Transform GetShownTransform(EditorScene world, Entity entity)
    {
        return ScenePlacement.GetShown(world, entity);
    }

    /// <summary>A boomed camera's arm: a line from its entity, the origin, to the camera at its end, and a dot on the origin.</summary>
    private static void DrawBoom(OverlayBuilder overlay, EditorScene world, Entity entity)
    {
        Transform end;
        if (!ScenePlacement.TryGetArmEnd(world, entity, out end))
        {
            return;
        }

        Transform origin = world.GetWorldTransform(entity);
        overlay.AddLine(origin.Position, end.Position, SelectionColor, SelectionLineWidth);
        overlay.AddHandle(origin.Position, 4, SelectionColor, SelectionColor);
    }

    /// <summary>A mesh's box, a point light's reach as three circles, a spot light's cone, a camera's view, or a volume's box.</summary>
    private void DrawSelection(OverlayBuilder overlay, EditorScene world, Entity selected, in Transform transform)
    {
        Matrix4x4 matrix = ToMatrix(transform);
        if (world.View.TryGetMeshBox(selected.Id, out Bounds box))
        {
            overlay.AddBox(box.Min, box.Max, matrix, SelectionColor, SelectionLineWidth);
        }

        Vector3 position = transform.Position;
        if (world.HasComponent(selected, "pointLight"))
        {
            float range = world.ReadNumber(selected, "pointLight", "range", 5);
            overlay.AddCircle(position, Vector3.UnitX, range, SelectionColor, ReachLineWidth);
            overlay.AddCircle(position, Vector3.UnitY, range, SelectionColor, ReachLineWidth);
            overlay.AddCircle(position, Vector3.UnitZ, range, SelectionColor, ReachLineWidth);
        }

        if (world.HasComponent(selected, "spotLight"))
        {
            float range = world.ReadNumber(selected, "spotLight", "range", 5);
            float outer = world.ReadNumber(selected, "spotLight", "outerAngle", 30);
            DrawCone(overlay, transform, range, outer);
        }

        if (world.HasComponent(selected, "camera"))
        {
            DrawFrustum(overlay, world, selected, transform);
        }

        string[] volumes = ["probeVolume", "fogVolume", "indoorVolume"];
        foreach (string volume in volumes)
        {
            if (world.HasComponent(selected, volume) && world.GetComponent(selected, volume) is System.Text.Json.Nodes.JsonObject held)
            {
                Vector3 size = ReadVector(held, "size", new Vector3(4, 3, 4));
                Vector3 half = size / 2;
                overlay.AddBox(-half, half, matrix, SelectionColor, SelectionLineWidth);
            }
        }

        if (world.GetComponent(selected, "trigger") is System.Text.Json.Nodes.JsonObject trigger
            && trigger["shape"] is System.Text.Json.Nodes.JsonObject shape)
        {
            Vector3 half = ReadVector(shape, "box", Vector3.Zero);
            if (half != Vector3.Zero)
            {
                overlay.AddBox(-half, half, matrix, SelectionColor, SelectionLineWidth);
            }
        }
    }

    private static Vector3 ReadVector(System.Text.Json.Nodes.JsonObject held, string key, Vector3 fallback)
    {
        if (held[key] is not System.Text.Json.Nodes.JsonArray array || array.Count < 3)
        {
            return fallback;
        }

        float x = (float)(array[0]?.GetValue<double>() ?? 0);
        float y = (float)(array[1]?.GetValue<double>() ?? 0);
        float z = (float)(array[2]?.GetValue<double>() ?? 0);
        return new Vector3(x, y, z);
    }

    /// <summary>The spot light's outer cone along its -Z, out to its range.</summary>
    private static void DrawCone(OverlayBuilder overlay, in Transform transform, float range, float outerAngle)
    {
        Vector3 apex = transform.Position;
        Vector3 direction = Vector3.Transform(-Vector3.UnitZ, transform.Rotation);
        float angle = float.DegreesToRadians(outerAngle);
        float radius = range * MathF.Tan(angle);
        Vector3 baseCentre = apex + (direction * range);
        overlay.AddCircle(baseCentre, direction, radius, SelectionColor, ReachLineWidth);
        OverlayBuilder.GetPlaneAxes(direction, out Vector3 first, out Vector3 second);
        for (int edge = 0; edge < ConeEdges; edge++)
        {
            float around = MathF.Tau * edge / ConeEdges;
            Vector3 offset = (first * MathF.Cos(around)) + (second * MathF.Sin(around));
            Vector3 rim = baseCentre + (offset * radius);
            overlay.AddLine(apex, rim, SelectionColor, ReachLineWidth);
        }
    }

    /// <summary>The camera's view volume along its -Z, from its near to its far plane, framed at a 16:9 aspect.</summary>
    private static void DrawFrustum(OverlayBuilder overlay, EditorScene world, Entity selected, in Transform transform)
    {
        string projection = world.ReadText(selected, "camera", "projection", "perspective");
        bool perspective = !string.Equals(projection, "orthographic", StringComparison.OrdinalIgnoreCase);
        float nearPlane = world.ReadNumber(selected, "camera", "near", 0.1f);
        float farPlane = world.ReadNumber(selected, "camera", "far", 200);
        float field = world.ReadNumber(selected, "camera", "fieldOfView", 50);
        float height = world.ReadNumber(selected, "camera", "height", 10);
        Span<Vector3> near = stackalloc Vector3[4];
        Span<Vector3> far = stackalloc Vector3[4];
        GetFrustumCorners(perspective, field, height, nearPlane, near);
        GetFrustumCorners(perspective, field, height, farPlane, far);
        for (int corner = 0; corner < 4; corner++)
        {
            near[corner] = transform.Position + Vector3.Transform(near[corner], transform.Rotation);
            far[corner] = transform.Position + Vector3.Transform(far[corner], transform.Rotation);
        }

        for (int corner = 0; corner < 4; corner++)
        {
            int next = (corner + 1) % 4;
            overlay.AddLine(near[corner], near[next], SelectionColor, ReachLineWidth);
            overlay.AddLine(far[corner], far[next], SelectionColor, ReachLineWidth);
            overlay.AddLine(near[corner], far[corner], SelectionColor, ReachLineWidth);
        }
    }

    /// <summary>The corners of the camera's view at a distance, in its own space, going round.</summary>
    private static void GetFrustumCorners(bool perspective, float fieldOfView, float height, float distance, Span<Vector3> corners)
    {
        float halfHeight = perspective
            ? distance * MathF.Tan(float.DegreesToRadians(fieldOfView) / 2)
            : height / 2;
        float halfWidth = halfHeight * FrustumAspect;
        corners[0] = new Vector3(-halfWidth, -halfHeight, -distance);
        corners[1] = new Vector3(halfWidth, -halfHeight, -distance);
        corners[2] = new Vector3(halfWidth, halfHeight, -distance);
        corners[3] = new Vector3(-halfWidth, halfHeight, -distance);
    }
}
