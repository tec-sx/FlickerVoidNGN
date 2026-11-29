using FlickerVoid.Editor.Core.Music;
using FlickerVoid.Engine.Audio.Music;
using FlickerVoid.Engine.Gameplay.Conditions;
using FlickerVoid.Engine.Gameplay.Facts;
using FlickerVoid.Engine.Gameplay.Tags;

namespace FlickerVoid.Editor.Core.Tests.Music;

public sealed class MusicPlanTests
{
    private static readonly MusicArrangement Cue = new() { Tempo = 96, BeatsPerBar = 4, PhraseBars = 4 };

    private static void ShouldMatch(IReadOnlyList<ArrangementClip> actual, params ArrangementClip[] expected)
    {
        actual.Should().HaveSameCount(expected);
        for (int index = 0; index < expected.Length; index++)
        {
            actual[index].Kind.Should().Be(expected[index].Kind);
            actual[index].Repeat.Should().Be(expected[index].Repeat);
            actual[index].Start.Should().BeApproximately(expected[index].Start, 1e-6);
            actual[index].Length.Should().BeApproximately(expected[index].Length, 1e-6);
        }
    }

    [Fact]
    public void LoopsATrackWithoutARequestThroughTheWholeCue()
    {
        MusicLayer track = new() { Name = "Bass" };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(Cue, track, new TrackLengths(4, 0, 0), [], 10);

        ShouldMatch(clips,
            new ArrangementClip(ArrangementKind.Loop, 0, 4, 0),
            new ArrangementClip(ArrangementKind.Loop, 4, 4, 1),
            new ArrangementClip(ArrangementKind.Loop, 8, 2, 2));
    }

    [Fact]
    public void BringsARequestedTrackInOnTheNextBarAfterItsFillIn()
    {
        MusicLayer track = new() { Name = "Drums", Triggers = [new Tag("Music.Asked")] };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(Cue, track, new TrackLengths(2, 1, 1), [new RehearsalSpan(6.4, 11.2)], 16);

        ShouldMatch(clips,
            new ArrangementClip(ArrangementKind.Wait, 6.4, 0.6, 0),
            new ArrangementClip(ArrangementKind.FillIn, 7, 1, 0),
            new ArrangementClip(ArrangementKind.Loop, 8, 2, 0),
            new ArrangementClip(ArrangementKind.Loop, 10, 2, 1),
            new ArrangementClip(ArrangementKind.FillOut, 12, 1, 0));
    }

    [Fact]
    public void NeverStartsTheLoopOfATrackNoLongerWantedDuringItsFillIn()
    {
        MusicLayer track = new() { Name = "Drums", Triggers = [new Tag("Music.Asked")] };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(Cue, track, new TrackLengths(2, 2, 1), [new RehearsalSpan(4.2, 5.5)], 16);

        clips.Select(clip => clip.Kind).Should().Equal(ArrangementKind.Wait, ArrangementKind.FillIn);
    }

    [Fact]
    public void KeepsASecondSpanFromStartingBeforeTheFirstHasStopped()
    {
        MusicLayer track = new() { Name = "Drums", Triggers = [new Tag("Music.Asked")] };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(Cue, track, new TrackLengths(1, 0, 0), [new RehearsalSpan(1, 3.5), new RehearsalSpan(3.6, 6)], 10);

        clips.Where(clip => clip.Kind == ArrangementKind.Loop).Select(clip => clip.Start).Should().Equal(1, 2, 3, 4, 5);
    }

    [Fact]
    public void StartsAtOnceInACueWithoutATempo()
    {
        MusicArrangement ambience = new() { Tempo = 0 };
        MusicLayer track = new() { Name = "Bed", Triggers = [new Tag("Music.Asked")] };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(ambience, track, new TrackLengths(2, 0, 0), [new RehearsalSpan(1.3, 4)], 8);

        ShouldMatch(clips,
            new ArrangementClip(ArrangementKind.Loop, 1.3, 2, 0),
            new ArrangementClip(ArrangementKind.Loop, 3.3, 0.7, 1));
    }

    [Fact]
    public void ScattersMarksAcrossTheTimeATrackIsWanted()
    {
        MusicLayer track = new() { Scatter = "Sounds/Bark.fvdata", EveryMin = 10, EveryMax = 10 };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(Cue, track, new TrackLengths(0, 0, 0), [], 24);

        clips.Should().OnlyContain(clip => clip.Kind == ArrangementKind.Scatter && clip.Length == 0);
        clips.Should().HaveCountGreaterThan(5);
        clips.Select(clip => clip.Start).Should().BeInAscendingOrder().And.OnlyContain(start => start >= 0 && start <= 24);
    }

    [Fact]
    public void MeasuresALayersFirstClipAndFillsFromTheirFilesRoundedToWholeBars()
    {
        MusicLayer loop = new() { Name = "Bass", Clips = [new MusicClip { Sound = "Bass.ogg" }], Fills = [new MusicFill { Kind = MusicFillKind.In, Sound = "In.ogg" }] };
        ClipCatalog catalog = new(file => file == "In.ogg" ? Clip(2.5) : Clip(10));

        TrackLengths measured = MusicPlan.Measure(Cue, loop, catalog);

        measured.Should().Be(new TrackLengths(4, 1, 0));
    }

    private static FlickerVoid.Engine.Audio.Mixing.SoundClip Clip(double seconds)
    {
        float[] samples = new float[(int)(seconds * 48000)];
        Array.Fill(samples, 0.5f);
        return new FlickerVoid.Engine.Audio.Mixing.SoundClip(samples, 1, 48000);
    }

    private static ConditionSet Hours(ConditionMode mode, params (FactCompare Compare, int Hour)[] tests)
    {
        ConditionSet set = new() { Mode = mode };
        foreach ((FactCompare compare, int hour) in tests)
        {
            set.Conditions.Add(new FactCondition { Fact = new Tag("Time.Hour"), Compare = compare, Value = hour });
        }

        return set;
    }

    [Fact]
    public void ReadsTheHoursATrackSoundsFromItsTimeConditions()
    {
        MusicPlan.GetHours(new ConditionSet()).Should().Equal(new RehearsalSpan(0, 24));
        MusicPlan.GetHours(Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 18))).Should().Equal(new RehearsalSpan(18, 24));
        MusicPlan.GetHours(Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 6), (FactCompare.Less, 19))).Should().Equal(new RehearsalSpan(6, 19));
        MusicPlan.GetHours(Hours(ConditionMode.Any, (FactCompare.GreaterOrEqual, 19), (FactCompare.Less, 6))).Should().Equal(new RehearsalSpan(0, 6), new RehearsalSpan(19, 24));
    }

    [Fact]
    public void LaysABedOutAsOneClipOverItsHours()
    {
        MusicArrangement ambience = new() { Tempo = 0 };
        MusicLayer bed = new() { Name = "Day", Clips = [new MusicClip { Sound = "Day.ogg" }], When = Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 6), (FactCompare.Less, 19)) };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(ambience, bed, new TrackLengths(1, 0, 0), [], 24);

        ShouldMatch(clips, new ArrangementClip(ArrangementKind.Loop, 6, 13, 0));
    }

    [Fact]
    public void ScattersMarksOnlyThroughTheHoursOfAnAmbienceTrack()
    {
        MusicArrangement ambience = new() { Tempo = 0 };
        MusicLayer dogs = new() { Name = "Dogs", Scatter = "Sounds/Bark.fvsound", When = Hours(ConditionMode.All, (FactCompare.GreaterOrEqual, 18)) };

        IReadOnlyList<ArrangementClip> clips = MusicPlan.Plan(ambience, dogs, new TrackLengths(0, 0, 0), [], 24);

        clips.Should().NotBeEmpty().And.OnlyContain(clip => clip.Start >= 18 && clip.Start <= 24 && clip.Kind == ArrangementKind.Scatter);
    }

    [Fact]
    public void CountsAnAmbienceBarAsAnHour()
    {
        MusicPlan.GetBarSeconds(new MusicArrangement { Tempo = 0 }).Should().Be(3600);
    }
}
