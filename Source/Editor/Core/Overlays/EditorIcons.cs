using System.Numerics;
using System.Text.Json.Nodes;

using Entity = Straylight.Editor.Game.SceneEntity;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Overlays;

/// <summary>
/// The icons that show and pick entities with nothing else to see: lights (in their colour), cameras, volumes by what reads them
/// (probes, fog, indoor, trigger, or none yet) and camera cues (an outlined camera with a trigger badge at the centre of their
/// trigger area, so they never look like cameras). They keep their size on screen and are drawn over everything, so a light inside a wall can still be clicked.
/// </summary>
public sealed class EditorIcons
{
    public const float SizePixels = 32;

    public static readonly Vector4 SelectedColor = new(1, 0.55f, 0.1f, 1);

    private static readonly Vector4 PlainColor = new(0.9f, 0.9f, 0.9f, 1);
    private readonly List<IconInstance> _icons = [];

    public IReadOnlyList<IconInstance> Icons => _icons;

    /// <summary>Gathers this frame's icons from the scene, the selected entity's in the selection colour; hidden entities have none.</summary>
    public void Collect(EditorScene world, Entity? selected)
    {
        _icons.Clear();
        foreach (Entity entity in world.Entities)
        {
            if (world.IsHidden(entity))
            {
                continue;
            }

            Vector3 position = ScenePlacement.GetShown(world, entity).Position;
            int before = _icons.Count;
            if (world.HasComponent(entity, "pointLight"))
            {
                Vector4 color = new(ReadColor(world, entity, "pointLight"), 1);
                Add(entity, position, EditorIcon.PointLight, color, selected);
            }
            else if (world.HasComponent(entity, "spotLight"))
            {
                Vector4 color = new(ReadColor(world, entity, "spotLight"), 1);
                Add(entity, position, EditorIcon.SpotLight, color, selected);
            }
            else if (world.HasComponent(entity, "camera"))
            {
                Add(entity, position, EditorIcon.Camera, PlainColor, selected);
            }
            else if (world.HasComponent(entity, "probes"))
            {
                Add(entity, position, EditorIcon.IrradianceVolume, PlainColor, selected);
            }
            else if (world.HasComponent(entity, "fog"))
            {
                Add(entity, position, EditorIcon.Fog, PlainColor, selected);
            }
            else if (world.HasComponent(entity, "indoor"))
            {
                Add(entity, position, EditorIcon.Indoor, PlainColor, selected);
            }

            if (world.HasComponent(entity, "cameraCue"))
            {
                Add(entity, position, EditorIcon.CameraCue, PlainColor, selected);
            }
            else if (world.HasComponent(entity, "trigger"))
            {
                Add(entity, position, EditorIcon.Trigger, PlainColor, selected);
            }

            if (_icons.Count == before && world.HasComponent(entity, "volume"))
            {
                Add(entity, position, EditorIcon.Volume, PlainColor, selected);
            }

            if (_icons.Count == before && !world.View.IsDrawn(entity.Id))
            {
                Add(entity, position, EditorIcon.Diamond, PlainColor, selected);
            }
        }
    }

    private static Vector3 ReadColor(EditorScene world, Entity entity, string kind)
    {
        JsonObject? light = world.GetComponent(entity, kind) as JsonObject;
        JsonArray? color = null;
        if (light is not null)
        {
            color = light["color"] as JsonArray;
        }

        if (color is not null && color.Count >= 3)
        {
            float r = (float)(color[0]?.GetValue<double>() ?? 1);
            float g = (float)(color[1]?.GetValue<double>() ?? 1);
            float b = (float)(color[2]?.GetValue<double>() ?? 1);
            return new Vector3(r, g, b);
        }

        return Vector3.One;
    }

    /// <summary>The entity whose icon covers the pixel, the nearest to the camera when several do.</summary>
    public Entity? HitTest(EditorCamera camera, Vector2 pixel, int width, int height)
    {
        Entity? nearest = null;
        float nearestDepth = float.PositiveInfinity;
        float half = SizePixels / 2;
        Transform eye = camera.ToTransform();
        foreach (IconInstance icon in _icons)
        {
            Vector2 centre = camera.Project(icon.Position, width, height);
            Vector2 offset = Vector2.Abs(pixel - centre);
            if (offset.X > half || offset.Y > half)
            {
                continue;
            }

            Vector3 toIcon = icon.Position - eye.Position;
            float depth = Vector3.Dot(toIcon, camera.Forward);
            if (depth > 0 && depth < nearestDepth)
            {
                nearest = icon.Entity;
                nearestDepth = depth;
            }
        }

        return nearest;
    }

    private void Add(Entity entity, Vector3 position, EditorIcon icon, Vector4 color, Entity? selected)
    {
        Vector4 shown = color;
        if (entity == selected)
        {
            shown = SelectedColor;
        }

        _icons.Add(new IconInstance(entity, position, icon, shown));
    }
}
