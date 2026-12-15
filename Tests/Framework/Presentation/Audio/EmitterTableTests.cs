using System;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Presentation.Audio.Tests;

public sealed class EmitterTableTests : IDisposable
{
    private const float Close = 0.001f;

    private readonly AudioManagerTestsBuilder _builder = new AudioManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void StartsAnEmittersSoundAsPlayBeginsAndStopsItWhenItsEntityIsDestroyed()
    {
        Build(true);
        Entity lantern = Lantern();
        (float playing, _) = _builder.Hear();

        _builder.Game.Entities.Destroy(lantern);
        _builder.Run();
        (float stopped, _) = _builder.Hear(AudioFormat.SampleRate / 4);

        playing.Should().BeApproximately(0.5f, Close);
        stopped.Should().Be(0);
        _builder.Audio.Emitters.Count.Should().Be(0);
    }

    [Fact]
    public void KeepsAnEmitterQuietWhileTheGameIsEditedAndStopsItWhenPlayStops()
    {
        _builder.Editing();
        Build(true);
        (float editing, _) = _builder.Hear();

        _builder.Game.Play();
        _builder.Run();
        (float playing, _) = _builder.Hear();
        _builder.Game.Stop();
        _builder.Run();
        (float stopped, _) = _builder.Hear(AudioFormat.SampleRate / 4);

        editing.Should().Be(0);
        playing.Should().BeApproximately(0.5f, Close);
        stopped.Should().Be(0);
    }

    [Fact]
    public void StartsAndStopsAnEmitterTheSceneLeftQuiet()
    {
        Build(false);
        Entity lantern = Lantern();
        EmitterTable emitters = _builder.Audio.Emitters;
        (float quiet, _) = _builder.Hear();

        emitters.Start(lantern);
        (float started, _) = _builder.Hear();
        emitters.Stop(lantern, 0.1f);
        (float stopped, _) = _builder.Hear(AudioFormat.SampleRate / 4);

        quiet.Should().Be(0);
        started.Should().BeApproximately(0.5f, Close);
        stopped.Should().Be(0);
        emitters.IsPlaying(lantern).Should().BeFalse();
    }

    [Fact]
    public void ChangesAnEmittersVolumeAsItPlays()
    {
        Build(true);
        Entity lantern = Lantern();
        _builder.Hear();

        _builder.Audio.Emitters.SetVolume(lantern, 0.5f);
        _builder.Run();

        (float heard, _) = _builder.Hear();
        heard.Should().BeApproximately(0.25f, Close);
        _builder.Audio.Emitters.GetVolume(lantern).Should().Be(0.5f);
    }

    [Fact]
    public void SavesWhetherAnEmitterPlaysAndHowLoud()
    {
        Build(true);
        Entity lantern = Lantern();
        EmitterTable emitters = _builder.Audio.Emitters;
        emitters.Stop(lantern, 0);
        emitters.SetVolume(lantern, 0.4f);
        _builder.Game.Saves.Write("Quick", SaveKindType.Quick);
        _builder.Run();
        emitters.Start(lantern);
        emitters.SetVolume(lantern, 1);

        _builder.Game.Saves.Load("Quick", out string problem).Should().BeTrue(problem);
        _builder.Run();

        Entity loaded = Lantern();
        emitters.IsPlaying(loaded).Should().BeFalse();
        emitters.GetVolume(loaded).Should().Be(0.4f);
        (float quiet, _) = _builder.Hear(AudioFormat.SampleRate / 4);
        emitters.Start(loaded);
        (float heard, _) = _builder.Hear();
        quiet.Should().Be(0);
        heard.Should().BeApproximately(0.2f, Close);
    }

    [Fact]
    public void WritesItsRowAsTheSceneFileHoldsIt()
    {
        Build(false);
        Entity lantern = Lantern();

        string written = SceneJson.Write(_builder.Game, lantern, "soundEmitter");

        written.Should().Be("{\"sound\":\"Sounds/Hum.slsound\",\"playing\":false}");
    }

    [Fact]
    public void SoundsAnEmitterAddedWhileTheGamePlaysAtOnce()
    {
        string hum = _builder.WithSound("Hum", "\"spatial\": false, \"loops\": true", 0.5f);
        _builder.Build();
        _builder.Run();
        Entity bell = _builder.AddEntity(System.Numerics.Vector3.Zero);

        _builder.Audio.Emitters.Add(bell, hum, true);
        _builder.Run();
        (float heard, _) = _builder.Hear();

        heard.Should().BeApproximately(0.5f, Close);
    }

    [Fact]
    public void QuietensAnEmitterWhileItsEntityIsInactive()
    {
        Build(true);
        Entity lantern = Lantern();

        _builder.Game.Entities.SetActive(lantern, false);
        _builder.Run();
        (float inactive, _) = _builder.Hear(AudioFormat.SampleRate / 4);
        _builder.Game.Entities.SetActive(lantern, true);
        _builder.Run();
        (float active, _) = _builder.Hear();

        inactive.Should().Be(0);
        active.Should().BeApproximately(0.5f, Close);
        _builder.Audio.Emitters.IsPlaying(lantern).Should().BeTrue();
    }

    private void Build(bool playing)
    {
        string hum = _builder.WithSound("Hum", "\"spatial\": false, \"loops\": true", 0.5f);
        string state = "";
        if (!playing)
        {
            state = ", \"playing\": false";
        }

        _builder.WithScene("{ \"entities\": [ { \"id\": \"0000000000000001\", \"name\": \"Lantern\", \"transform\": { }, \"soundEmitter\": { \"sound\": \"" + hum + "\"" + state + " } } ] }");
        _builder.Build();
        _builder.Run();
    }

    private Entity Lantern()
    {
        return _builder.Game.Names.Find(new EntityId(1));
    }
}
