using System.Numerics;

using Arch.Core;

using FlickerVoid.EditorLegacy.Core.Cameras;
using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Cameras.Triggers;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class MusicAreaLabelsTests
{
    private readonly World _world = World.Create();

    [Fact]
    public void LabelsEachMusicAreaWithItsNameAndTheTagsItAsksForInTheColourOfWhatTheyBringInAtTheCentreOfItsBox()
    {
        Transform transform = new() { Position = new Vector3(2, 0, 0) };
        TriggerArea area = new() { Size = new Vector3(4, 2, 4), Offset = new Vector3(0, 1, 0) };
        MusicArea music = new() { Asks = [new Tag("Drums"), new Tag("Hats")] };
        _world.Create(transform, area, music, new EntityName("Inn Room Music"));
        _world.Create(transform, area);
        EditorCamera camera = new();
        camera.LookAt(Vector3.Zero, 0.3f, -0.4f, 10);

        IReadOnlyList<MusicAreaLabel> labels = MusicAreaLabels.Collect(_world, camera, 640, 480, tag => tag == "Drums" ? "EditorCue2" : null);

        MusicAreaLabel label = labels.Should().ContainSingle().Which;
        label.Name.Should().Be("Inn Room Music");
        label.Asks.Should().Equal(new AreaAsk("Drums", "EditorCue2"), new AreaAsk("Hats", null));
        label.X.Should().BeInRange(0, 640);
        label.Y.Should().BeInRange(0, 480);
    }
}
