using System;
using System.Globalization;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Tests.Scenes;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Tests.Overlays;

/// <summary>An open scene to add lights, cameras and cues to, seen by an editor camera looking at the origin from 10 m in a 640x480 viewport.</summary>
internal sealed class EditorIconsTestsBuilder : IDisposable
{
    public const int Width = 640;
    public const int Height = 480;

    private readonly EditorSceneTestsBuilder _scene = new EditorSceneTestsBuilder();

    public EditorIconsTestsBuilder()
    {
        _scene.Open("Scenes/Icons.slscene", string.Empty);
        Camera.LookAt(Vector3.Zero, 0.3f, -0.4f, 10);
    }

    public EditorScene World
    {
        get { return _scene.Scene; }
    }

    public EditorCamera Camera { get; } = new EditorCamera();

    public Entity AddPointLight(Vector3 position, Vector3 color)
    {
        JsonObject light = new JsonObject();
        light["color"] = ToArray(color);
        return Add(position, "pointLight", light);
    }

    public Entity AddSpotLight(Vector3 position)
    {
        return Add(position, "spotLight", new JsonObject());
    }

    public Entity AddCamera(Vector3 position)
    {
        return Add(position, "camera", new JsonObject());
    }

    /// <summary>A trigger area with a camera cue, its box centred on its entity.</summary>
    public Entity AddCameraCue(Vector3 position)
    {
        JsonObject trigger = JsonNode.Parse("{ \"shape\": { \"box\": [2, 1, 2] } }")!.AsObject();
        Entity cue = Add(position, "trigger", trigger);
        World.AddComponent(cue, "cameraCue");
        return cue;
    }

    public Entity AddIrradianceVolume(Vector3 position)
    {
        return AddVolume(position, "probes");
    }

    /// <summary>A 2 m volume box that the given kind reads; none for an empty kind.</summary>
    public Entity AddVolume(Vector3 position, string kind)
    {
        JsonObject volume = JsonNode.Parse("{ \"shape\": \"box\", \"size\": [2, 2, 2] }")!.AsObject();
        JsonObject transform = new JsonObject();
        transform["position"] = ToArray(position);
        JsonObject entry = new JsonObject();
        entry["name"] = "Volume " + World.Entities.Count.ToString(CultureInfo.InvariantCulture);
        entry["transform"] = transform;
        entry["volume"] = volume;
        if (kind.Length > 0)
        {
            entry[kind] = new JsonObject();
        }

        return World.AddEntity(entry);
    }

    /// <summary>An entity with a place only, which the game draws nothing for.</summary>
    public Entity AddEmpty(Vector3 position)
    {
        JsonObject transform = new JsonObject();
        transform["position"] = ToArray(position);
        JsonObject entry = new JsonObject();
        entry["name"] = "Empty";
        entry["transform"] = transform;
        return World.AddEntity(entry);
    }

    /// <summary>An entity the game draws a mesh for.</summary>
    public Entity AddMesh(Vector3 position)
    {
        JsonObject look = new JsonObject();
        look["mesh"] = Straylight.Editor.Tests.TestGameSetup.BoxModel;
        Entity entity = Add(position, "meshLook", look);
        World.ShowChanges();
        return entity;
    }

    /// <summary>An entity with the two kinds, empty, in that order.</summary>
    public Entity AddWith(Vector3 position, string first, string second)
    {
        Entity entity = Add(position, first, new JsonObject());
        World.AddComponent(entity, second);
        return entity;
    }

    /// <summary>A drawn mesh with the kind added after it.</summary>
    public Entity AddMeshWith(Vector3 position, string kind)
    {
        Entity entity = AddMesh(position);
        World.AddComponent(entity, kind);
        World.ShowChanges();
        return entity;
    }

    public void Dispose()
    {
        _scene.Dispose();
    }

    private Entity Add(Vector3 position, string kind, JsonObject component)
    {
        JsonObject transform = new JsonObject();
        transform["position"] = ToArray(position);
        JsonObject entry = new JsonObject();
        entry["name"] = kind + " " + World.Entities.Count.ToString(CultureInfo.InvariantCulture);
        entry["transform"] = transform;
        entry[kind] = component;
        return World.AddEntity(entry);
    }

    private static JsonArray ToArray(Vector3 value)
    {
        return new JsonArray((double)value.X, (double)value.Y, (double)value.Z);
    }
}
