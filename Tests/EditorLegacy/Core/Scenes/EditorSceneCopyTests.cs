using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Scenes;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Scenes;

public sealed class EditorSceneCopyTests : IDisposable
{
    private const string Room = """{ "entities": [ { "name": "Lamp", "components": { "transform": {} } }, { "name": "Box", "components": { "transform": {} } } ] }""";

    private readonly EditorSceneTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void CopiesTheOpenLevelWithItsUnsavedEditsIntoAGameOfItsOwn()
    {
        _builder.WithScene("Room.fvscene", Room).Open("Room.fvscene");
        EditorScene scene = _builder.Scene;
        Entity lamp = scene.Find("Lamp")!.Value;
        Transform moved = new() { Position = new Vector3(2, 1, 0) };
        scene.SetComponent(lamp, moved);

        using SceneCopy copy = scene.Copy()!;

        copy.Game.Should().NotBeSameAs(scene.Game);
        Entity copied = FindNamed(copy.Game.World, "Lamp");
        copy.Game.World.Get<Transform>(copied).Position.Should().Be(moved.Position);
        copy.Game.World.Set(copied, new Transform { Position = new Vector3(5, 0, 0) });
        scene.Game.World.Get<Transform>(lamp).Position.Should().Be(moved.Position);
    }

    [Fact]
    public void CopiesNothingWithoutAnOpenLevel()
    {
        _builder.Scene.Copy().Should().BeNull();
    }

    private static Entity FindNamed(World world, string name)
    {
        Entity found = Entity.Null;
        QueryDescription query = new QueryDescription().WithAll<EntityName>();
        world.Query(in query, (Entity entity, ref EntityName entityName) =>
        {
            if (entityName.Value == name)
            {
                found = entity;
            }
        });
        return found;
    }
}
