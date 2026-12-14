using System.Numerics;
using System.Text.Json;

using Arch.Core;

using FlickerVoid.EditorLegacy.Persistence.Projects;
using FlickerVoid.EditorLegacy.Projects;
using FlickerVoid.EngineLegacy.Rendering.Lighting;
using FlickerVoid.EngineLegacy.Rendering.PostProcessing;
using FlickerVoid.EngineLegacy.Rendering.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Tests.Projects;

public sealed class ScenePlayerTests : IDisposable
{
    private const string Room = """{ "entities": [ { "name": "Lamp", "components": { "transform": {} } } ] }""";

    private readonly ScenePlayerTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void PlaysTheWorldAsItIsNowWithoutSavingTheScene()
    {
        Entity lamp = _builder.Scenes.WithScene("Scenes/Room.fvscene", Room).Open("Scenes/Room.fvscene");
        _builder.Scenes.Scene.Game.World.Get<Transform>(lamp).Position = new Vector3(2, 1, 0);

        RunningGame? played = _builder.Build().Play(new LightingMood());

        played.Should().BeSameAs(_builder.Game);
        string[] expected = ["--scene", ".play/Room.fvscene", "--mood", ".play/Room.fvmood", "--ready"];
        _builder.Launcher.Received(1).Start(ScenePlayerTestsBuilder.Program, Arg.Is<IReadOnlyList<string>>(arguments => arguments.SequenceEqual(expected)));
        _builder.Scenes.ReadScene(".play/Room.fvscene").Should().Contain("\"position\":[2,1,0]");
        _builder.Scenes.ReadScene("Scenes/Room.fvscene").Should().Be(Room);
    }

    [Fact]
    public void PlaysWithTheMoodTheViewportShows()
    {
        _builder.Scenes.WithScene("Room.fvscene", Room).Open("Room.fvscene");
        LightingMood mood = new() { Exposure = 2.5f, Tonemapper = Tonemapper.Aces };

        _builder.Build().Play(mood);

        string written = _builder.Scenes.ReadScene(".play/Room.fvmood");
        LightingMood played = JsonSerializer.Deserialize(written, RenderingJsonContext.Default.LightingMood)!;
        played.Should().Be(mood);
    }

    [Fact]
    public void PlaysTheScenesOwnMoodAndEnvironmentWhenGivenNoMood()
    {
        _builder.Scenes.WithScene("Room.fvscene", Room).Open("Room.fvscene");

        _builder.Build().Play(null);

        string[] expected = ["--scene", ".play/Room.fvscene", "--ready"];
        _builder.Launcher.Received(1).Start(ScenePlayerTestsBuilder.Program, Arg.Is<IReadOnlyList<string>>(arguments => arguments.SequenceEqual(expected)));
    }

    [Fact]
    public void CannotPlayAWorldWithoutASceneFile()
    {
        RunningGame? played = _builder.Build().Play(new LightingMood());

        played.Should().BeNull();
        _builder.Launcher.DidNotReceiveWithAnyArgs().Start(default!, default!);
    }
}
