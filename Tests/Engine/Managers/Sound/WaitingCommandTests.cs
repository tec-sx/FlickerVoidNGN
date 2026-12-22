using Microsoft.Extensions.Logging;

using Straylight.Engine.Managers.Sound.Mixing;

namespace Straylight.Engine.Managers.Sound.Tests;

/// <summary>
/// The queue to the sound thread holds a fixed number of commands. While it is full, a command that changes the mix for good waits
/// on the main thread and is sent again at the next <see cref="SoundManager.Update"/>; of a voice's volumes and direction only the
/// latest waits, and only a voice to start is let go.
/// </summary>
public sealed class WaitingCommandTests : IDisposable
{
    private readonly SoundManagerTestsBuilder _builder = new SoundManagerTestsBuilder();
    private readonly SoundManager _sound;
    private readonly VoiceHandle _voice;

    public WaitingCommandTests()
    {
        _sound = _builder.Build();
        SoundClip clip = _builder.Constant(1000, 0.25f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);
        description.Loops = true;
        _voice = _sound.Play(clip, in description);
        _builder.Render(1024);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AStopSentWhileTheQueueIsFullStillStopsTheVoice()
    {
        FillTheQueue();

        _sound.Stop(_voice, 0);
        float[] heard = RenderOverFrames(4);

        heard.Should().OnlyContain(sample => sample == 0, "the stop waited for room and was sent again");
        _sound.IsPlaying(_voice).Should().BeFalse();
    }

    [Fact]
    public void AVolumeSetOnceWhileTheQueueIsFullStillReachesTheVoice()
    {
        FillTheQueue();

        _sound.SetVoice(_voice, 0, 0);
        float[] heard = RenderOverFrames(4);

        heard.Should().OnlyContain(sample => sample == 0, "a sender that sends only changes never sends it again");
    }

    [Fact]
    public void APitchSetOnceWhileTheQueueIsFullStillReachesTheVoice()
    {
        SoundClip clip = _builder.Constant(AudioFormat.BlockFrames * 80);
        VoiceHandle voice = _builder.Play(clip);
        _builder.Render(AudioFormat.BlockFrames);
        FillTheQueue();

        _sound.SetPitch(voice, 8);
        RenderOverFrames(24);

        _sound.IsPlaying(voice).Should().BeFalse("at eight times the pitch it is through its 80 blocks in some 14");
    }

    [Fact]
    public void AVolumeSentAfterOneThatWaitedStands()
    {
        FillTheQueue();
        _sound.SetVoice(_voice, 0, 0);
        _builder.Render(1024);

        _sound.SetVoice(_voice, 1, 1);
        float[] heard = RenderOverFrames(4);

        heard.Should().OnlyContain(sample => sample == 0.25f, "the volume that waited is older than the one sent");
    }

    [Fact]
    public void ABusSetWhileTheQueueIsFullIsSetOnceThereIsRoom()
    {
        FillTheQueue();

        _sound.SetBus(AudioBusType.Effects, 0);
        float[] heard = RenderOverFrames(4);

        heard.Should().OnlyContain(sample => sample == 0, "the bus's gain of 0 reached the mix");
    }

    [Fact]
    public void CommandsThatWaitedAreSentInTheirOrder()
    {
        FillTheQueue();

        _sound.PauseBus(AudioBusType.Effects, true);
        _sound.SetBus(AudioBusType.Effects, 0);
        _sound.SetReverb(0, 0.5f, 0.5f);
        _sound.SetBus(AudioBusType.Effects, 1);
        _sound.PauseBus(AudioBusType.Effects, false);
        float[] heard = RenderOverFrames(4);

        heard.Should().Contain(sample => sample != 0, "the last word on the bus is a gain of 1, not paused");
    }

    [Fact]
    public void KeepsOnlyTheLastOfASettingWhileItWaits()
    {
        FillTheQueue();
        _sound.SetBus(AudioBusType.Effects, 0.5f);

        long before = GC.GetAllocatedBytesForCurrentThread();
        for (int index = 0; index < 5000; index++)
        {
            _sound.SetBus(AudioBusType.Effects, 0);
            _sound.SetReverb(0, 0.5f, 0.5f);
            _sound.PauseBus(AudioBusType.Music, (index & 1) == 0);
        }

        long allocated = GC.GetAllocatedBytesForCurrentThread() - before;
        float[] heard = RenderOverFrames(4);

        allocated.Should().Be(0, "a setting that waits takes the place of the one of its kind already waiting");
        heard.Should().OnlyContain(sample => sample == 0);
    }

    [Fact]
    public void StartsNoVoiceWhileCommandsWait()
    {
        FillTheQueue();
        _sound.Stop(_voice, 0);
        SoundClip clip = _builder.Constant(1000, 0.5f);
        VoiceDescription description = new VoiceDescription(AudioBusType.Effects);

        VoiceHandle refused = _sound.Play(clip, in description);
        RenderOverFrames(4);
        VoiceHandle started = _sound.Play(clip, in description);

        refused.IsNone.Should().BeTrue("a voice started before the stop that waits could take the stop meant for another");
        started.IsNone.Should().BeFalse("the queue has room again");
    }

    [Fact]
    public void TellsOnceOfCommandsLetGoAndOfThoseThatWait()
    {
        FillTheQueue();
        _sound.Stop(_voice, 0);

        _sound.Update();
        _sound.Update();

        List<string> warnings = _builder.GetMessages(LogLevel.Warning);
        warnings.Should().ContainSingle();
        warnings[0].Should().Contain("0 voices").And.Contain("77 ");
        warnings[0].Should().Contain("wait");
    }

    // More settings of a voice than the queue holds, with no block mixed in between: the first 1,024 fill it, the latest of the rest waits.
    private void FillTheQueue()
    {
        for (int index = 0; index < Mixer.CommandCapacity + 76; index++)
        {
            _sound.SetVoice(_voice, 1, 1);
        }
    }

    // A few frames of the game: the sound thread mixes a block, the main thread updates; the last block's samples are returned.
    private float[] RenderOverFrames(int frames)
    {
        float[] heard = _builder.Render(1024);
        for (int frame = 0; frame < frames; frame++)
        {
            _sound.Update();
            heard = _builder.Render(1024);
        }

        _sound.Update();
        return heard;
    }
}
