using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

namespace Straylight.Editor.Core.Tests.Music;

/// <summary>Builds a scene of music areas, each a box of 8 by 3 by 8 metres around its place activated by the role Role.Fox, and a fox with that role.</summary>
internal sealed class ListenerAreasTestsBuilder : IDisposable
{
    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();
    private readonly List<string> _entries = new List<string>();
    private int _next = 1;

    public ListenerAreasTestsBuilder WithArea(string name, Vector3 position, string kind)
    {
        string entry = "{ \"id\": \"" + NextId() + "\", \"name\": \"" + name + "\", \"transform\": { \"position\": " + Write(position) + " }, "
            + "\"trigger\": { \"kind\": \"" + kind + "\", \"activatedBy\": \"Role.Fox\", \"shape\": { \"box\": [4, 1.5, 4] } } }";
        _entries.Add(entry);
        return this;
    }

    public ListenerAreasTestsBuilder WithListener(Vector3 position)
    {
        string entry = "{ \"id\": \"" + NextId() + "\", \"name\": \"Fox\", \"transform\": { \"position\": " + Write(position) + " }, \"tags\": [ \"Role.Fox\" ] }";
        _entries.Add(entry);
        return this;
    }

    public ListenerAreasTestsBuilder WithEntity(string name, Vector3 position)
    {
        string entry = "{ \"id\": \"" + NextId() + "\", \"name\": \"" + name + "\", \"transform\": { \"position\": " + Write(position) + " } }";
        _entries.Add(entry);
        return this;
    }

    public EditorScene Build()
    {
        string entities = string.Join(", ", _entries);
        return _scene.Open("Scenes/Areas.slscene", entities);
    }

    public void Dispose()
    {
        _scene.Dispose();
    }

    private string NextId()
    {
        string id = _next.ToString("x16", CultureInfo.InvariantCulture);
        _next++;
        return id;
    }

    private static string Write(Vector3 point)
    {
        return string.Format(CultureInfo.InvariantCulture, "[{0}, {1}, {2}]", point.X, point.Y, point.Z);
    }
}
