using System.Numerics;
using System.Text.Json.Nodes;

using Entity = Straylight.Editor.Game.SceneEntity;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Overlays;

/// <summary>
/// The icons that show and pick entities the game draws nothing for: the icon of the entity's first component that names one
/// (<see cref="ComponentIcons"/>: lights in their colour, cameras, probes, fog, indoor, camera cues, decals), a trigger's or else a volume's
/// when none does, as those carry the others, else a diamond; a light's shows on a drawn entity too. They keep their size on screen
/// and are drawn over everything, so a light inside a wall can still be clicked.
/// </summary>
public sealed class EditorIcons
{
    public const float SizePixels = 32;

    public static readonly Vector4 SelectedColor = new(1, 0.55f, 0.1f, 1);

    private static readonly Vector4 PlainColor = new(0.9f, 0.9f, 0.9f, 1);
    private readonly List<IconInstance> _icons = [];

    public IReadOnlyList<IconInstance> Icons => _icons;

    /// <summary>The icon each component kind names.</summary>
    public ComponentIcons Kinds { get; } = new ComponentIcons();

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

            EditorIcon icon = EditorIcon.Diamond;
            string named = string.Empty;
            int best = int.MaxValue;
            foreach (KeyValuePair<string, JsonNode?> property in entity.Entry)
            {
                EditorIcon found;
                int rank;
                if (Entity.IsComponent(property.Key) && Kinds.TryGet(property.Key, out found, out rank) && rank < best)
                {
                    icon = found;
                    named = property.Key;
                    best = rank;
                }
            }

            bool always = named.Length > 0 && Kinds.IsAlways(named);
            if (!always && world.View.IsDrawn(entity.Id))
            {
                continue;
            }

            Vector4 color = PlainColor;
            if (icon == EditorIcon.PointLight || icon == EditorIcon.SpotLight)
            {
                Vector3 light = ReadColor(world, entity, named);
                color = new Vector4(light, 1);
            }

            Vector3 position = ScenePlacement.GetShown(world, entity).Position;
            Add(entity, position, icon, color, selected);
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
