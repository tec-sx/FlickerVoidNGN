using System.Numerics;
using Straylight.Engine.Managers.Graphics.Cameras;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Entities;
using Straylight.Framework.Presentation.Direction.Cameras;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Presentation.Audio.Tests;

public sealed class AudioManagerTests : IDisposable
{
    private const string Flat = "\"spatial\": false";
    private const float Close = 0.001f;

    private readonly AudioManagerTestsBuilder _builder = new AudioManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AGameWithoutPresentationOrSoundHasNoAudioAndReadsItsKindsQuietly()
    {
        string scene = """{ "entities": [ { "id": "0000000000000001", "transform": { }, "soundEmitter": { "sound": "Sounds/Hum.slsound" } } ] }""";
        _builder.WithScene(scene).WithoutPresentation();

        Game game = _builder.Build();
        _builder.Run();

        game.Audio.Should().BeNull();
        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void PlaysAFlatSoundAtItsVolume()
    {
        string chime = _builder.WithSound("Chime", "\"spatial\": false, \"volume\": 0.5", 0.5f);
        _builder.Build();

        VoiceHandle voice = _builder.Audio.PlayFlat(_builder.FindSound(chime));

        (float left, float right) = _builder.Hear();
        voice.IsNone.Should().BeFalse();
        left.Should().BeApproximately(0.25f, Close);
        right.Should().BeApproximately(0.25f, Close);
    }

    [Fact]
    public void PlaysASoundFileNamedDirectlyAsItIsOnTheInterfaceBus()
    {
        _builder.WithFile("Click.wav", WavFile.Constant(AudioFormat.SampleRate, 0.5f));
        _builder.Build();

        SoundDefinition click = _builder.FindSound("Click.wav");
        _builder.Audio.PlayFlat(click);

        (float left, float right) = _builder.Hear();
        click.Bus.Should().Be(AudioBusType.Interface);
        click.Spatial.Should().BeFalse();
        left.Should().BeApproximately(0.5f, Close);
        right.Should().BeApproximately(0.5f, Close);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LoopsASoundThatLoopsAndPlaysOnceOneThatDoesNot(bool loops)
    {
        _builder.WithFile("Hit.wav", WavFile.Constant(4800, 0.5f));
        _builder.WithFile("Hit.slsound", "{ \"clips\": [ \"Hit.wav\" ], \"spatial\": false, \"loops\": " + Lower(loops) + " }");
        _builder.Build();

        VoiceHandle voice = _builder.Audio.PlayFlat(_builder.FindSound("Hit.slsound"));
        (float left, _) = _builder.Hear(AudioFormat.BlockFrames * 40);
        _builder.Run();

        _builder.Audio.IsPlaying(voice).Should().Be(loops);
        float expected = 0;
        if (loops)
        {
            expected = 0.5f;
        }

        left.Should().BeApproximately(expected, Close);
    }

    [Fact]
    public void HearsASoundOnTheRightLouderInTheRightEar()
    {
        string knock = _builder.WithSound("Knock", "", 0.5f);
        _builder.Build();

        _builder.Audio.Play(_builder.FindSound(knock), new Vector3(3, 0, 0));

        (float left, float right) = _builder.Hear();
        right.Should().BeGreaterThan(left * 2);
        left.Should().BeGreaterThan(0);
    }

    [Fact]
    public void TurnsTheEarsWithTheListener()
    {
        string knock = _builder.WithSound("Knock", "", 0.5f);
        _builder.Build();
        Quaternion aboutTurn = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);

        _builder.Audio.SetListener(new Vector3(0, 5, 0), aboutTurn, Entity.None);
        _builder.Audio.Play(_builder.FindSound(knock), new Vector3(3, 5, 0));

        (float left, float right) = _builder.Hear();
        left.Should().BeGreaterThan(right * 2);
    }

    [Fact]
    public void FollowsTheEntityItPlaysOn()
    {
        string rattle = _builder.WithSound("Rattle", "\"loops\": true", 0.5f);
        _builder.Build();
        Entity cart = _builder.AddEntity(new Vector3(3, 0, 0));
        _builder.Audio.Play(_builder.FindSound(rattle), cart);
        _builder.Run();

        _builder.Move(cart, new Vector3(-3, 0, 0));
        _builder.Run();

        (float left, float right) = _builder.Hear();
        left.Should().BeGreaterThan(right * 2);
    }

    [Fact]
    public void FadesASoundWithTheSquareOfItsDistanceBetweenNearAndRange()
    {
        string knock = _builder.WithSound("Knock", "\"near\": 2, \"range\": 12", 1f);
        _builder.Build();

        _builder.Audio.Play(_builder.FindSound(knock), new Vector3(0, 0, -7));

        (float left, float right) = _builder.Hear();
        float ahead = MathF.Cos(MathF.PI / 4);
        left.Should().BeApproximately(ahead * 0.25f, Close, "halfway from near to the range is a quarter");
        right.Should().BeApproximately(ahead * 0.25f, Close);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void IsNotHeardBeyondItsRangeWhereAOneShotTakesNoVoice(bool loops)
    {
        string knock = _builder.WithSound("Knock", "\"range\": 10, \"loops\": " + Lower(loops), 0.5f);
        _builder.Build();

        VoiceHandle voice = _builder.Audio.Play(_builder.FindSound(knock), new Vector3(0, 0, -12));

        (float left, float right) = _builder.Hear();
        voice.IsNone.Should().Be(!loops, "a loop is heard once it comes nearer, a one-shot never is");
        left.Should().Be(0);
        right.Should().Be(0);
    }

    [Fact]
    public void DropsAPlayInsideItsThrottle()
    {
        string step = _builder.WithSound("Step", "\"spatial\": false, \"throttle\": 1", 0.5f);
        _builder.Build();
        SoundDefinition sound = _builder.FindSound(step);

        VoiceHandle first = _builder.Audio.PlayFlat(sound);
        VoiceHandle tooSoon = _builder.Audio.PlayFlat(sound);
        _builder.Run(1.1f);
        VoiceHandle later = _builder.Audio.PlayFlat(sound);

        first.IsNone.Should().BeFalse();
        tooSoon.IsNone.Should().BeTrue();
        later.IsNone.Should().BeFalse();
    }

    [Fact]
    public void NeverPlaysTheSameClipTwiceRunning()
    {
        string step = _builder.WithSound("Step", Flat, 0.25f, 0.5f, 0.75f);
        _builder.Build();
        SoundDefinition sound = _builder.FindSound(step);
        List<float> heard = new List<float>();

        for (int play = 0; play < 30; play++)
        {
            VoiceHandle voice = _builder.Audio.PlayFlat(sound);
            (float left, _) = _builder.Hear();
            heard.Add(MathF.Round(left, 2));
            _builder.Audio.Stop(voice, 0);
            _builder.Run();
        }

        for (int play = 1; play < heard.Count; play++)
        {
            heard[play].Should().NotBe(heard[play - 1]);
        }

        heard.Should().Contain(0.25f).And.Contain(0.5f).And.Contain(0.75f);
    }

    [Fact]
    public void VariesVolumeAndPitchWithinTheirSpreads()
    {
        string step = _builder.WithSound("Step", "\"spatial\": false, \"volumeSpread\": 0.5, \"pitchSpread\": 0.2", 0.5f);
        _builder.Build();
        SoundDefinition sound = _builder.FindSound(step);
        HashSet<float> heard = new HashSet<float>();

        for (int play = 0; play < 10; play++)
        {
            VoiceHandle voice = _builder.Audio.PlayFlat(sound);
            (float left, _) = _builder.Hear();
            left.Should().BeInRange(0.249f, 0.501f);
            heard.Add(left);
            _builder.Audio.Stop(voice, 0);
            _builder.Run();
        }

        heard.Count.Should().BeGreaterThan(1);
    }

    [Fact]
    public void StartsASoundAskedForWithADelayThatLate()
    {
        string creak = _builder.WithSound("Creak", "", 0.5f);
        _builder.Build();
        Entity door = _builder.AddEntity(new Vector3(0, 0, -1));

        _builder.Audio.Play(_builder.FindSound(creak), door, 0.1f);
        _builder.Run(0.05f);
        float early = _builder.HeardAt(_builder.Position - 1);
        _builder.Run(0.1f);

        early.Should().Be(0);
        _builder.HeardAt(_builder.Position - 1).Should().BeGreaterThan(0.3f);
    }

    [Theory]
    [InlineData(true, 0.5f)]
    [InlineData(false, 1f)]
    public void LowersASoundBehindAWallWhenWallsDullIt(bool occluded, float share)
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true, \"occluded\": " + Lower(occluded), 0.5f);
        _builder.Build();
        _builder.Audio.Play(_builder.FindSound(hum), new Vector3(0, 0, -6));
        _builder.Run(0.2f);
        (float open, _) = _builder.Hear();

        _builder.AddWall(new Vector3(0, 0, -3), new Vector3(2, 2, 0.2f));
        _builder.Run(0.5f);

        (float walled, _) = _builder.Hear();
        open.Should().BeGreaterThan(0.1f);
        walled.Should().BeApproximately(open * share, 0.005f, "a constant passes the low-pass filter, so only the gain tells");
    }

    [Fact]
    public void ASoundsGroupIsTheEditorsOwnSoItIsNotTold()
    {
        _builder.WithFile("Hit.wav", WavFile.Constant(4800, 0.5f));
        _builder.WithFile("Hit.slsound", "{ \"clips\": [ \"Hit.wav\" ], \"group\": \"Sound.Hits\" }");
        _builder.Build();

        _builder.FindSound("Hit.slsound");

        _builder.CountWarnings().Should().Be(0);
    }

    [Fact]
    public void FindsNoSoundItCannotPlayAndTellsOnce()
    {
        _builder.WithFile("Broken.slsound", "{ \"clips\": [ \"Missing.wav\" ] }");
        _builder.WithFile("Empty.slsound", "{ }");
        _builder.Build();

        for (int asked = 0; asked < 2; asked++)
        {
            _builder.Audio.Library.FindSound("Nowhere.slsound").Should().BeNull();
            _builder.Audio.Library.FindSound("Broken.slsound").Should().BeNull();
            _builder.Audio.Library.FindSound("Empty.slsound").Should().BeNull();
        }

        _builder.CountWarnings().Should().Be(3);
    }

    [Fact]
    public void KnowsWhenASoundHasEnded()
    {
        _builder.WithFile("Blip.wav", WavFile.Constant(100, 0.5f));
        _builder.Build();

        VoiceHandle voice = _builder.Audio.PlayFlat(_builder.FindSound("Blip.wav"));
        bool during = _builder.Audio.IsPlaying(voice);
        _builder.Run(0.02f);

        during.Should().BeTrue();
        _builder.Audio.IsPlaying(voice).Should().BeFalse();
    }

    [Fact]
    public void ReadsASoundAgainOnceItsFileChanged()
    {
        _builder.WithFile("Chime0.wav", WavFile.Constant(AudioFormat.SampleRate, 0.5f));
        _builder.WithFile("Chime.slsound", "{ \"clips\": [ \"Chime0.wav\" ], \"volume\": 0.5 }");
        _builder.Build();
        SoundDefinition before = _builder.FindSound("Chime.slsound");

        _builder.Files.Change("Chime.slsound", "{ \"clips\": [ \"Chime0.wav\" ], \"volume\": 0.8 }");
        _builder.Run();

        before.Volume.Should().Be(0.5f);
        _builder.FindSound("Chime.slsound").Volume.Should().Be(0.8f);
    }

    [Fact]
    public void CountsTheVoicesItPlays()
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true", 0.5f);
        string chime = _builder.WithSound("Chime", Flat, 0.5f);
        _builder.Build();

        _builder.Audio.Play(_builder.FindSound(hum), new Vector3(1, 0, 0));
        _builder.Audio.PlayFlat(_builder.FindSound(chime));
        _builder.Run();
        AudioStatistics statistics = new AudioStatistics();
        _builder.Audio.GetStatistics(ref statistics);

        statistics.Sounds.Should().Be(2);
        statistics.Placed.Should().Be(1);
    }

    [Fact]
    public void CountsTheSoundsStartedOnceTheyHaveEnded()
    {
        string chime = _builder.WithSound("Chime", Flat, 0.5f);
        _builder.Build();

        _builder.Audio.PlayFlat(_builder.FindSound(chime));
        _builder.Audio.PlayFlat(_builder.FindSound(chime));
        _builder.Run(1.1f);
        AudioStatistics statistics = new AudioStatistics();
        _builder.Audio.GetStatistics(ref statistics);

        statistics.Started.Should().Be(2);
        statistics.Sounds.Should().Be(0);
    }

    private static string Lower(bool value)
    {
        if (value)
        {
            return "true";
        }

        return "false";
    }

    [Fact]
    public void HearsFromTheListenersPlaceTurnedAsThePictureIs()
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true, \"range\": 10", 0.5f);
        _builder.Build();
        Entity player = _builder.AddEntity(new Vector3(100, 0, 0));
        Entity camera = _builder.AddEntity(new Vector3(100, 30, 0));
        CameraDescription lens = new CameraDescription();
        lens.Projection = CameraProjection.Perspective(60, 0.1f, 1000);
        _builder.Game.Direction!.Cameras.Add(camera, in lens);
        _builder.Game.Direction.Show(camera);
        _builder.Audio.SetListener(player, 1.5f);
        _builder.Audio.Play(_builder.FindSound(hum), new Vector3(103, 1.5f, 0));

        _builder.Run();
        (float left, float right) = _builder.Hear();
        Transform turned = _builder.Game.Transforms.GetLocal(camera);
        turned.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        _builder.Game.Transforms.SetLocal(camera, in turned);
        _builder.Run();
        (float turnedLeft, float turnedRight) = _builder.Hear();

        _builder.Audio.ListenerPosition.Should().Be(new Vector3(100, 1.5f, 0));
        right.Should().BeGreaterThan(left * 2);
        turnedLeft.Should().BeGreaterThan(turnedRight * 2);
    }

    [Fact]
    public void HearsFromTheCameraShownWithNoListenerOrOnceItIsGone()
    {
        _builder.Build();
        Entity player = _builder.AddEntity(new Vector3(100, 0, 0));
        Entity camera = _builder.AddEntity(new Vector3(7, 8, 9));
        CameraDescription lens = new CameraDescription();
        lens.Projection = CameraProjection.Perspective(60, 0.1f, 1000);
        _builder.Game.Direction!.Cameras.Add(camera, in lens);
        _builder.Game.Direction.Show(camera);

        _builder.Run();
        Vector3 alone = _builder.Audio.ListenerPosition;
        _builder.Audio.SetListener(player, 0);
        _builder.Run();
        Vector3 listening = _builder.Audio.ListenerPosition;
        _builder.Game.Entities.Destroy(player);
        _builder.Run();

        alone.Should().Be(new Vector3(7, 8, 9));
        listening.Should().Be(new Vector3(100, 0, 0));
        _builder.Audio.ListenerPosition.Should().Be(new Vector3(7, 8, 9));
    }

    [Fact]
    public void RefusesEarsThatAreNowhere()
    {
        _builder.Build();
        Vector3 before = _builder.Audio.ListenerPosition;

        Action nowhere = () => _builder.Audio.SetListener(new Vector3(float.NaN, 0, 0), Quaternion.Identity, Entity.None);
        Action unturned = () => _builder.Audio.SetListener(Vector3.One, default(Quaternion), Entity.None);
        Action high = () => _builder.Audio.SetListener(Entity.None, float.PositiveInfinity);

        nowhere.Should().Throw<ArgumentException>();
        unturned.Should().Throw<ArgumentException>();
        high.Should().Throw<ArgumentException>();
        _builder.Audio.ListenerPosition.Should().Be(before);
    }

    [Fact]
    public void GivesALouderSoundTheVoiceOfTheQuietestWhenTheyAreShort()
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true, \"spatial\": false, \"volume\": 0.1", 0.1f);
        string whisper = _builder.WithSound("Whisper", "\"loops\": true, \"spatial\": false, \"volume\": 0.05", 0.1f);
        string shout = _builder.WithSound("Shout", "\"spatial\": false", 0.1f);
        string click = _builder.WithSound("Click", "\"spatial\": false, \"bus\": \"interface\"", 0.1f);
        _builder.Build();
        VoiceHandle quiet = _builder.Audio.PlayFlat(_builder.FindSound(whisper));
        int most = SoundManager.MaxVoices - AudioManager.ReservedVoices;
        for (int i = 1; i < most; i++)
        {
            _builder.Audio.PlayFlat(_builder.FindSound(hum));
        }

        VoiceHandle louder = _builder.Audio.PlayFlat(_builder.FindSound(hum));
        VoiceHandle loud = _builder.Audio.PlayFlat(_builder.FindSound(shout));
        VoiceHandle clicked = _builder.Audio.PlayFlat(_builder.FindSound(click));
        _builder.Run(0.05f);
        AudioStatistics statistics = new AudioStatistics();
        _builder.Audio.GetStatistics(ref statistics);

        loud.IsNone.Should().BeFalse();
        clicked.IsNone.Should().BeFalse();
        _builder.Audio.IsPlaying(quiet).Should().BeFalse("the quietest gave way");
        statistics.Refused.Should().Be(0);
        louder.IsNone.Should().BeFalse("it is louder than the whisper");
    }

    [Fact]
    public void RefusesASoundNoLouderThanTheOnesPlayingWhenVoicesAreShort()
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true, \"spatial\": false", 0.1f);
        _builder.Build();
        int most = SoundManager.MaxVoices - AudioManager.ReservedVoices;
        for (int i = 0; i < most; i++)
        {
            _builder.Audio.PlayFlat(_builder.FindSound(hum)).IsNone.Should().BeFalse();
        }

        VoiceHandle refused = _builder.Audio.PlayFlat(_builder.FindSound(hum));
        AudioStatistics statistics = new AudioStatistics();
        _builder.Audio.GetStatistics(ref statistics);

        refused.IsNone.Should().BeTrue();
        statistics.Refused.Should().Be(1);
        statistics.Voices.Should().Be(most);
    }

    [Theory]
    [InlineData("true")]
    [InlineData("false")]
    public void ALoopEndsWithTheEntityItPlaysOnAndAOneShotPlaysOut(string spatial)
    {
        string hum = _builder.WithSound("Hum", "\"loops\": true, \"spatial\": " + spatial, 0.5f);
        string knock = _builder.WithSound("Knock", "\"spatial\": " + spatial, 0.5f);
        _builder.Build();
        Entity cart = _builder.AddEntity(new Vector3(1, 0, 0));
        VoiceHandle loop = _builder.Audio.Play(_builder.FindSound(hum), cart);
        VoiceHandle once = _builder.Audio.Play(_builder.FindSound(knock), cart);
        _builder.Run();

        _builder.Game.Entities.Destroy(cart);
        _builder.Run(0.3f);

        _builder.Audio.IsPlaying(loop).Should().BeFalse();
        _builder.Audio.IsPlaying(once).Should().BeTrue();
    }

    [Theory]
    [InlineData("Case.slsound", """
        { "clips": [ "Sounds/Drip0.wav" ], "bus": "effects", "volume": 1, "volumeSpread": 0.1, "pitch": 1, "pitchSpread": 0.1, "spatial": true, "near": 1, "range": 20,
          "loops": false, "occluded": true, "throttle": 0.1 }
        """)]
    [InlineData("Case.slmix", """
        { "states": [ { "name": "Mix.Talk", "fade": 0.3, "ducks": [ { "bus": "music", "gain": 0.5, "cutoff": 800 } ] } ] }
        """)]
    public void NoWrongValueInASoundFilePassesUntold(string path, string sample)
    {
        SweepResult result = Sweep.Run(sample, item => ReadsWithAWord(path, item), TimeSpan.FromSeconds(10));

        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadsWithAWord(string path, SweepCase item)
    {
        using AudioManagerTestsBuilder builder = new AudioManagerTestsBuilder().WithFile(path, item.Json);
        builder.WithSound("Drip", "", 0.5f);
        builder.Build();
        if (path.EndsWith(".slmix", StringComparison.Ordinal))
        {
            builder.Audio.Mix.Load(path);
        }
        else
        {
            builder.Audio.Library.FindSound(path);
        }

        return builder.CountWarnings() > 0;
    }
}
