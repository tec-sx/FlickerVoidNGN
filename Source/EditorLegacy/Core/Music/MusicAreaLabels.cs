using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>Finds the music areas of a scene and where their name chips hang in a viewport, each tag in the colour of what it brings in.</summary>
public static class MusicAreaLabels
{
    private static readonly QueryDescription Areas = new QueryDescription().WithAll<MusicArea, TriggerArea, Transform>();

    /// <summary>The labels of the areas in view; <paramref name="tint"/> gives the theme colour of what a tag brings in, or null.</summary>
    public static IReadOnlyList<MusicAreaLabel> Collect(World world, EditorCamera camera, int width, int height, Func<string, string?>? tint = null)
    {
        List<MusicAreaLabel> labels = [];
        world.Query(in Areas, (Entity entity, ref MusicArea music, ref TriggerArea area, ref Transform transform) =>
        {
            string name = world.TryGet(entity, out EntityName named) ? named.Value : "Music area";
            Matrix4x4 matrix = transform.ToMatrix();
            Vector3 top = area.Offset + new Vector3(0, area.Size.Y / 2, 0);
            Vector3 point = Vector3.Transform(top, matrix);
            Vector2 pixel = camera.Project(point, width, height);
            if (pixel.X >= 0 && pixel.X <= width && pixel.Y >= 0 && pixel.Y <= height)
            {
                List<AreaAsk> asks = [.. music.Asks.Select(tag => new AreaAsk(tag.Name, tint?.Invoke(tag.Name)))];
                labels.Add(new MusicAreaLabel(name, asks, pixel.X, pixel.Y));
            }
        });
        return labels;
    }
}
