using System.Numerics;

using Arch.Core;

using FlickerVoid.EngineLegacy.Rendering.Cameras;
using FlickerVoid.EngineLegacy.Rendering.Extraction;
using FlickerVoid.EngineLegacy.Rendering.GlobalIllumination;
using FlickerVoid.EngineLegacy.Rendering.Instancing;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.Meshes;
using FlickerVoid.EngineLegacy.Rendering.Moods;
using FlickerVoid.EngineLegacy.Rendering.Outlines;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Greyboxes;

namespace FlickerVoid.EngineLegacy.Rendering.Tests.Extraction;

/// <summary>Builds an Arch world with rendering components and extracts it into a render scene.</summary>
internal sealed class WorldExtractorTestsBuilder : IDisposable
{
    private readonly World _world = World.Create();
    private readonly RenderScene _scene = new();

    public WorldExtractorTestsBuilder WithCamera(Camera camera, Vector3 position)
    {
        Transform transform = new() { Position = position };
        _world.Create(camera, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithActiveCamera(Camera camera, Vector3 position, ActiveCamera active)
    {
        Transform transform = new() { Position = position };
        _world.Create(camera, transform, active);
        return this;
    }

    public WorldExtractorTestsBuilder WithMesh(string mesh, Transform transform)
    {
        MeshRenderer renderer = new() { Mesh = mesh };
        _world.Create(renderer, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithMesh(string mesh, Transform transform, Outline outline)
    {
        MeshRenderer renderer = new() { Mesh = mesh };
        _world.Create(renderer, transform, outline);
        return this;
    }

    public WorldExtractorTestsBuilder WithMesh(string mesh, out int id)
    {
        MeshRenderer renderer = new() { Mesh = mesh };
        Entity entity = _world.Create(renderer, new Transform());
        id = entity.Id;
        return this;
    }

    public WorldExtractorTestsBuilder WithBatch(InstanceBatch batch, out int id)
    {
        Entity entity = _world.Create(new InstancedMesh(batch));
        id = entity.Id;
        return this;
    }

    public WorldExtractorTestsBuilder WithHiddenBatch(InstanceBatch batch)
    {
        _world.Create(new InstancedMesh(batch), new Hidden());
        return this;
    }

    public WorldExtractorTestsBuilder WithDoorway(Doorway doorway, Transform transform)
    {
        _world.Create(doorway, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithEnvironment(SceneEnvironment environment)
    {
        _world.Create(environment);
        return this;
    }

    public WorldExtractorTestsBuilder WithGreybox(Greybox greybox, Transform transform)
    {
        _world.Create(greybox, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithPointLight(PointLight light, Vector3 position)
    {
        Transform transform = new() { Position = position };
        _world.Create(light, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithSpotLight(SpotLight light, Transform transform)
    {
        _world.Create(light, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithFogVolume(FogVolume volume, Transform transform)
    {
        _world.Create(volume, transform);
        return this;
    }

    public WorldExtractorTestsBuilder WithVolume(IrradianceVolume volume, Vector3 center)
    {
        Transform transform = new() { Position = center };
        _world.Create(volume, transform);
        return this;
    }

    /// <summary>Gives every entity made so far the mark, as the editor marks the rest of a level.</summary>
    public WorldExtractorTestsBuilder MarkAll<T>(T mark)
        where T : struct
    {
        List<Entity> entities = [];
        QueryDescription all = new();
        _world.Query(in all, entities.Add);
        foreach (Entity entity in entities)
        {
            _world.Add(entity, mark);
        }

        return this;
    }

    /// <summary>Extracts the world into the same scene each call, as the renderer does every frame.</summary>
    public RenderScene Extract()
    {
        WorldExtractor extractor = new();
        extractor.Extract(_world, _scene);
        return _scene;
    }

    public RenderCamera? FindCamera() => ActiveCamera.Find(_world);

    public void Dispose()
    {
        World.Destroy(_world);
    }
}
