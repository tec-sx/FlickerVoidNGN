using System;
using System.Numerics;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Audio.Tests;

public sealed class MixStatesTests : IDisposable
{
    private const float Close = 0.001f;

    private const string Hall = """
        { "entities": [ { "id": "0000000000000001", "name": "Hall", "transform": { "position": [0, 1.5, 0] }, "trigger": { "kind": "Room", "shape": { "box": [2, 1.5, 2] } }, "audioRoom": { "wet": 0.5, "size": 0.8 } } ] }
        """;

    private const string Talking = """
        { "states": [ { "name": "Mix.Talking", "fade": 0.4, "ducks": [ { "bus": "music", "gain": 0.5 } ] } ] }
        """;

    private readonly AudioManagerTestsBuilder _builder = new AudioManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LowersAndDullsTheAmbienceWhileTheEarsAreInARoom()
    {
        string room = """{ "entities": [ { "id": "0000000000000001", "transform": { "position": [0, 1.5, 0] }, "trigger": { "kind": "Room", "shape": { "box": [2, 1.5, 2] } } } ] }""";
        string bed = _builder.WithScene(room).WithSound("Street", "\"spatial\": false, \"loops\": true, \"bus\": \"ambience\"", 0.5f);
        _builder.Build();
        _builder.Audio.SetListener(new Vector3(10, 0, 0), Quaternion.Identity, Entity.None);
        _builder.Audio.PlayFlat(_builder.FindSound(bed));
        _builder.Run();
        (float outside, _) = _builder.Hear(AudioFormat.SampleRate);
        bool indoorsOutside = _builder.Audio.IsIndoors;

        _builder.Audio.SetListener(new Vector3(0, 0.5f, 0), Quaternion.Identity, Entity.None);
        _builder.Run(1);
        (float inside, _) = _builder.Hear(AudioFormat.SampleRate);

        indoorsOutside.Should().BeFalse();
        _builder.Audio.IsIndoors.Should().BeTrue();
        _builder.Audio.Mix.IsOn(_builder.Audio.Mix.Indoors).Should().BeTrue();
        outside.Should().BeApproximately(0.5f, Close);
        inside.Should().BeApproximately(0.3f, Close, "indoors lowers the ambience to 0.6 and dulls it, which a constant passes");
    }

    [Fact]
    public void RingsTheWorldsSoundsOnInARoomWithAReverb()
    {
        string knock = _builder.WithScene(Hall).WithSound("Knock", "\"spatial\": false", 0.5f);
        _builder.Build();
        _builder.Audio.SetListener(new Vector3(0, 0.5f, 0), Quaternion.Identity, Entity.None);
        _builder.Run();
        _builder.Audio.PlayFlat(_builder.FindSound(knock));
        _builder.Hear(AudioFormat.SampleRate + 1000);

        (double left, double right) = _builder.HearEnergy(AudioFormat.SampleRate);

        (left + right).Should().BeGreaterThan(1);
    }

    [Fact]
    public void LeavesNoTailOutdoors()
    {
        string knock = _builder.WithScene(Hall).WithSound("Knock", "\"spatial\": false", 0.5f);
        _builder.Build();
        _builder.Audio.SetListener(new Vector3(10, 0, 0), Quaternion.Identity, Entity.None);
        _builder.Run();
        _builder.Audio.PlayFlat(_builder.FindSound(knock));
        _builder.Hear(AudioFormat.SampleRate + 1000);

        (double left, double right) = _builder.HearEnergy(AudioFormat.SampleRate);

        (left + right).Should().Be(0);
    }

    [Fact]
    public void HoldsTheWorldsSoundsButOnlyLowersTheMusicWhileTheGameIsPaused()
    {
        string song = _builder.WithSound("Song", "\"spatial\": false, \"loops\": true, \"bus\": \"music\"", 0.25f);
        string hum = _builder.WithSound("Hum", "\"spatial\": false, \"loops\": true", 0.5f);
        _builder.Build();
        _builder.Audio.PlayFlat(_builder.FindSound(song));
        _builder.Audio.PlayFlat(_builder.FindSound(hum));
        Tag test = _builder.Game.Tags.Get("Pause.Test");

        _builder.Game.Pauses.Set(test, true);
        _builder.Run(1);
        (float paused, _) = _builder.Hear();
        _builder.Game.Pauses.Set(test, false);
        _builder.Run(1);
        (float resumed, _) = _builder.Hear();

        paused.Should().BeApproximately(0.175f, Close, "the hum holds and the music plays at 0.7");
        resumed.Should().BeApproximately(0.75f, Close);
    }

    [Fact]
    public void LowersTheMusicWhileAStateTheGameTurnedOnHolds()
    {
        string song = _builder.WithFile("Audio/Game.slmix", Talking).WithSound("Song", "\"spatial\": false, \"loops\": true, \"bus\": \"music\"", 0.5f);
        _builder.Build();
        MixStates mix = _builder.Audio.Mix;
        mix.Load("Audio/Game.slmix");
        Tag talking = _builder.Game.Tags.Get("Mix.Talking");
        _builder.Audio.PlayFlat(_builder.FindSound(song));
        _builder.Run();
        (float before, _) = _builder.Hear();

        mix.Set(talking, true);
        _builder.Run(1);
        (float during, _) = _builder.Hear();
        mix.Set(talking, false);
        _builder.Run(1);
        (float after, _) = _builder.Hear();

        before.Should().BeApproximately(0.5f, Close);
        during.Should().BeApproximately(0.25f, Close);
        after.Should().BeApproximately(0.5f, Close);
    }

    [Fact]
    public void FadesAStateInOverItsFade()
    {
        _builder.WithFile("Audio/Game.slmix", Talking);
        _builder.Build();
        MixStates mix = _builder.Audio.Mix;
        mix.Load("Audio/Game.slmix");
        Tag talking = _builder.Game.Tags.Get("Mix.Talking");

        mix.Set(talking, true);
        _builder.Run(0.2f);

        mix.IsOn(talking).Should().BeTrue();
        mix.GetWeight(talking).Should().BeApproximately(0.5f, 0.03f);
    }

    [Fact]
    public void TakesAFilesStateInPlaceOfOneOfTheSameName()
    {
        string room = """{ "entities": [ { "id": "0000000000000001", "transform": { "position": [0, 1.5, 0] }, "trigger": { "kind": "Room", "shape": { "box": [2, 1.5, 2] } } } ] }""";
        string indoors = """{ "states": [ { "name": "Mix.Indoors", "fade": 0, "ducks": [ { "bus": "effects", "gain": 0.2 } ] } ] }""";
        string hum = _builder.WithScene(room).WithFile("Audio/Game.slmix", indoors).WithSound("Hum", "\"spatial\": false, \"loops\": true", 0.5f);
        _builder.Build();
        _builder.Audio.Mix.Load("Audio/Game.slmix");
        _builder.Audio.SetListener(new Vector3(0, 0.5f, 0), Quaternion.Identity, Entity.None);
        _builder.Audio.PlayFlat(_builder.FindSound(hum));

        _builder.Run();

        (float heard, _) = _builder.Hear();
        heard.Should().BeApproximately(0.1f, Close);
    }

    [Fact]
    public void FollowsTheVolumeSettings()
    {
        string hum = _builder.WithSound("Hum", "\"spatial\": false, \"loops\": true", 0.5f);
        _builder.Build();
        _builder.Audio.PlayFlat(_builder.FindSound(hum));
        _builder.Audio.Mix.Set(_builder.Audio.Mix.Indoors, true);
        _builder.Run(1);

        _builder.Sound.Settings.Master.Set(0.5f);
        _builder.Sound.Settings.Effects.Set(0.5f);
        _builder.Run();

        (float left, _) = _builder.Hear();
        left.Should().BeApproximately(0.125f, Close, "a state that lowers nothing on the effects leaves them to the settings");
    }
}
