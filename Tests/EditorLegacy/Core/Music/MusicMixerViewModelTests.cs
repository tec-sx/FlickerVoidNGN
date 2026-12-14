using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Mixing;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class MusicMixerViewModelTests
{
    [Fact]
    public void HoldsEachStripsPeakAndMarksTheOnesThatWentOverFullScale()
    {
        using MusicMixerViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass", gain: 2).WithLayer("Pad", gain: 2);
        MusicMixerViewModel mixer = builder.Build();
        BusStripViewModel master = mixer.Buses.First(strip => strip.Bus == AudioBusType.Master);

        builder.Play(mixer);
        builder.Pump(mixer, 60);
        double held = builder.Layers[0].PeakHold;
        builder.Layers[0].Level = 0;
        builder.Pump(mixer, 1);

        held.Should().BeInRange(0.5, 0.7, "a layer at +6 dB of a loop peaking near 0.3");
        builder.Layers[0].PeakHold.Should().BeGreaterThanOrEqualTo(held, "the hold stays at the loudest peak");
        builder.Layers[0].IsClipped.Should().BeFalse();
        master.PeakHold.Should().BeGreaterThan(1);
        master.IsClipped.Should().BeTrue("the two layers together went over full scale");
        mixer.ResetHoldsCommand.Execute(null);
        master.PeakHold.Should().Be(0);
        builder.Layers[0].PeakHold.Should().Be(0);
    }

    [Fact]
    public void LimitsThePreviewThroughTheMastersStrip()
    {
        using MusicMixerViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass");
        MusicMixerViewModel mixer = builder.Build();

        mixer.LimiterCeiling.Should().Be(-0.1, "the mix stays a tenth of a decibel under full scale");
        mixer.LimiterInput.Should().Be(0);
        mixer.LimiterCeilingText.Should().Be("-0.1 dB");
        builder.Play(mixer);
        mixer.LimiterInput = 30;
        mixer.LimiterCeiling = 2;
        builder.Pump(mixer, 60);

        mixer.LimiterInput.Should().Be(24);
        mixer.LimiterCeiling.Should().Be(0, "the ceiling never goes over full scale");
        builder.Preview.Audio.Settings.LimiterInput.Value.Should().Be(24);
        builder.Preview.Audio.Settings.LimiterCeiling.Value.Should().Be(0);
        mixer.ReductionText.Should().StartWith("-").And.EndWith(" dB", "a loop raised 24 dB is turned down");
    }

    [Fact]
    public void MarksTheStripsOfWhatIsHeardAndKeepsThemStillBetweenBeats()
    {
        using MusicMixerViewModelTestsBuilder builder = new();
        builder.WithLayer("Bass").WithLayer("Drums", tag: "Drums");
        MusicMixerViewModel mixer = builder.Build();
        BusStripViewModel Strip(AudioBusType bus) => mixer.Buses.First(strip => strip.Bus == bus);

        builder.Play(mixer);
        builder.Pump(mixer, 60);

        builder.Layers[0].IsSounding.Should().BeTrue();
        builder.Layers[1].IsSounding.Should().BeFalse("it waits to be asked for");
        Strip(AudioBusType.Music).IsSounding.Should().BeTrue();
        Strip(AudioBusType.Master).IsSounding.Should().BeTrue();
        Strip(AudioBusType.Dialogue).IsSounding.Should().BeFalse("no layer goes to it");
        builder.Layers[0].Level = 0;
        builder.Pump(mixer, 1);
        builder.Layers[0].IsSounding.Should().BeTrue("a quiet moment between beats is not silence");

        builder.Layers[0].Muted = true;
        builder.Pump(mixer, 1);
        builder.Layers[0].IsSounding.Should().BeFalse();
        Strip(AudioBusType.Music).IsSounding.Should().BeFalse();
        Strip(AudioBusType.Master).IsSounding.Should().BeFalse();
        builder.Layers[0].Muted = false;
        builder.Pump(mixer, 1, playing: false);
        builder.Layers[0].IsSounding.Should().BeFalse();
    }

    [Fact]
    public void ListsTheProjectsMixStatesAndWordsWhatTheyDo()
    {
        using MusicMixerViewModelTestsBuilder builder = new();
        MusicMixerViewModel mixer = builder.Build();

        mixer.MixStates.Select(state => state.Name).Should().Contain(["Indoors", "Talking", "Hub open", "Paused"]);
        mixer.MixStates.First(state => state.Name == "Indoors").Summary.Should().Contain("Ambience dulled to 1.2 kHz");
        mixer.HasMixStates.Should().BeTrue();
    }

    [Fact]
    public void PutsTheMasterStripLastAfterEveryBus()
    {
        using MusicMixerViewModelTestsBuilder builder = new();
        MusicMixerViewModel mixer = builder.Build();

        mixer.Buses.Select(strip => strip.Bus).Should().Equal(AudioBusType.Music, AudioBusType.Ambience, AudioBusType.Effects, AudioBusType.Dialogue, AudioBusType.Interface, AudioBusType.Master);
    }
}
