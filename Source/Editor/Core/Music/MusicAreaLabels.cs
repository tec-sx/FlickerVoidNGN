using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Music;

/// <summary>Finds the music areas of a scene and where their name chips hang in a viewport, each tag in the colour of what it brings in.</summary>
public static class MusicAreaLabels
{
    /// <summary>The labels of the areas in view; <paramref name="tint"/> gives the theme colour of what a tag brings in, or null.</summary>
    public static IReadOnlyList<MusicAreaLabel> Collect(EditorScene scene, EditorCamera camera, int width, int height, Func<string, string?>? tint)
    {
        List<MusicAreaLabel> labels = new List<MusicAreaLabel>();
        List<Entity> areas = ListenerAreas.FindAreas(scene);
        for (int i = 0; i < areas.Count; i++)
        {
            Entity area = areas[i];
            string name = area.Name;
            if (name.Length == 0)
            {
                name = "Music area";
            }

            Vector3 point = ListenerAreas.FindTop(scene, area);
            Vector2 pixel = camera.Project(point, width, height);
            if (pixel.X < 0 || pixel.X > width || pixel.Y < 0 || pixel.Y > height)
            {
                continue;
            }

            string ask = ListenerAreas.GetAsk(area);
            string? theme = null;
            if (tint is not null)
            {
                theme = tint(ask);
            }

            AreaAsk[] asks = new AreaAsk[] { new AreaAsk(ask, theme) };
            labels.Add(new MusicAreaLabel(name, asks, pixel.X, pixel.Y));
        }

        return labels;
    }
}
