using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Music;
using Straylight.Editor.Core.Scenes;

namespace Straylight.Editor.Core.Tests.Music;

[Collection(Straylight.Editor.Tests.GameCollection.Name)]
public sealed class MusicAreaLabelsTests : IDisposable
{
    private readonly ListenerAreasTestsBuilder _builder = new ListenerAreasTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LabelsEachMusicAreaWithItsNameAndTheTagItAsksForInTheColourOfWhatItBringsInAtTheTopOfItsBox()
    {
        _builder.WithArea("Inn Room Music", new Vector3(2, 0, 0), "Music.Drums");
        _builder.WithEntity("Bell", new Vector3(2, 0, 0));
        EditorScene scene = _builder.Build();
        EditorCamera camera = new EditorCamera();
        camera.LookAt(Vector3.Zero, 0.3f, -0.4f, 10);

        IReadOnlyList<MusicAreaLabel> labels = MusicAreaLabels.Collect(scene, camera, 640, 480, Tint);

        MusicAreaLabel label = labels.Should().ContainSingle().Which;
        label.Name.Should().Be("Inn Room Music");
        label.Asks.Should().Equal(new AreaAsk("Music.Drums", "EditorCue2"));
        label.X.Should().BeInRange(0, 640);
        label.Y.Should().BeInRange(0, 480);
    }

    private static string? Tint(string tag)
    {
        if (tag == "Music.Drums")
        {
            return "EditorCue2";
        }

        return null;
    }
}
