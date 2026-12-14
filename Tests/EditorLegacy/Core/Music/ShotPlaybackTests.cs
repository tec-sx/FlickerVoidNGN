using FlickerVoid.EditorLegacy.Core.Music;
using FlickerVoid.EngineLegacy.Audio.Music;

namespace FlickerVoid.EditorLegacy.Core.Tests.Music;

public sealed class ShotPlaybackTests
{
    private readonly ShotPlaybackTestsBuilder _builder = new();

    [Fact]
    public void KnowsTheBlockQueuedUntilItStartsOrIsDropped()
    {
        _builder.WithShots("Bell");
        ShotPlayback shots = _builder.Build();
        MusicShot bell = _builder.Arrangement.Shots[0];

        shots.Handle(ShotPlaybackTestsBuilder.Queued("Bell", 1));

        shots.IsQueued(bell, 1).Should().BeTrue();
        shots.IsQueued(bell, 0).Should().BeFalse();
        shots.GetQueued().Should().Equal((bell, 1));

        shots.Handle(ShotPlaybackTestsBuilder.Dropped("Bell", 1));

        shots.IsQueued(bell, 1).Should().BeFalse();
        shots.GetQueued().Should().BeEmpty();
    }

    [Fact]
    public void FillsAPlayingBlockAsItPlaysThenLetsItGo()
    {
        _builder.WithShots("Bell");
        ShotPlayback shots = _builder.Build();
        MusicShot bell = _builder.Arrangement.Shots[0];
        shots.Handle(ShotPlaybackTestsBuilder.Queued("Bell", 0));

        shots.Handle(ShotPlaybackTestsBuilder.Started("Bell", 0, 2));

        shots.IsQueued(bell, 0).Should().BeFalse();
        shots.GetProgress(bell, 0).Should().Be(0);
        shots.GetProgress(bell, 1).Should().Be(double.NaN);

        shots.Tick(0.5);

        shots.GetProgress(bell, 0).Should().BeApproximately(0.25, 1e-9);

        shots.Handle(ShotPlaybackTestsBuilder.Ended("Bell", 0));

        shots.GetProgress(bell, 0).Should().Be(double.NaN);
    }

    [Fact]
    public void MeasuresTheSoundOfAShotWhoseLengthTheMusicDoesNotTell()
    {
        _builder.WithShots("Bell");
        _builder.Lengths["Music/Bell.ogg"] = 0.004;
        ShotPlayback shots = _builder.Build();
        MusicShot bell = _builder.Arrangement.Shots[0];

        shots.Handle(ShotPlaybackTestsBuilder.Started("Bell", 1, 0));
        shots.Tick(0.002);

        shots.GetProgress(bell, 1).Should().BeApproximately(0.5, 1e-9);
    }

    [Fact]
    public void IgnoresTheShotsOfOtherArrangementsAndLetsEverythingGoWhenCleared()
    {
        _builder.WithShots("Bell");
        ShotPlayback shots = _builder.Build();
        MusicShot bell = _builder.Arrangement.Shots[0];

        shots.Handle(new MusicShotEvent("Music/Hub.fvmusic", "Bell", MusicShotEventKind.Queued, 0, 0, 0));
        shots.IsQueued(bell, 0).Should().BeFalse();

        shots.Handle(ShotPlaybackTestsBuilder.Queued("Bell", 0));
        shots.Handle(ShotPlaybackTestsBuilder.Started("Bell", 1));
        shots.Clear();

        shots.IsQueued(bell, 0).Should().BeFalse();
        shots.GetProgress(bell, 1).Should().Be(double.NaN);
    }
}
