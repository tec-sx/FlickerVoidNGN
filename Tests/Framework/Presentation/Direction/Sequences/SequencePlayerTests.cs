using System.Numerics;
using Straylight.Engine.Graphics.Cameras;
using Straylight.Framework.Direction.Cameras;
using Straylight.Framework.Direction.Sequences;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Direction.Tests.Sequences;

public sealed class SequencePlayerTests : IDisposable
{
    private const string Slide = """
        {
          "skippable": true,
          "tracks": [
            { "target": "Track.Position.X",
              "value": { "keys": [ { "time": 0, "value": 0, "ease": "linear" }, { "time": 1, "value": 10, "ease": "linear" } ] },
              "marks": [ { "time": 0.25, "mark": "Cue.Door" }, { "time": 0.75, "mark": "Cue.Bell" } ] }
          ]
        }
        """;

    private const string Yard = """
        {
          "entities": [
            { "id": "00000000000000a1", "name": "Gate", "transform": { "position": [0, 0, 0] } },
            { "id": "00000000000000c1", "name": "Camera", "transform": { "position": [0, 0, 0] }, "camera": { } }
          ]
        }
        """;

    private readonly DirectionManagerTestsBuilder _builder = new DirectionManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ATrackSetsItsTargetOverTimeAndTheSequenceEndsAtItsLastKey()
    {
        _builder.WithFile("Sequences/Slide.slsequence", Slide).Build();
        Entity gate = _builder.AddEntity(Vector3.Zero);
        SequencePlayer player = _builder.Direction.Sequences;

        SequenceHandle play = player.Play(Find("Sequences/Slide.slsequence"), gate);
        _builder.Run(0.5f);
        float half = _builder.Game.Transforms.GetLocal(gate).Position.X;
        _builder.Run(0.6f);

        half.Should().BeApproximately(5, 1e-3f);
        _builder.Game.Transforms.GetLocal(gate).Position.X.Should().Be(10);
        _builder.Game.Transforms.GetCarrier(gate).Should().Be(gate, "it moves by itself");
        player.IsPlaying(play).Should().BeFalse();
        player.Count.Should().Be(0);
    }

    [Fact]
    public void ManyPlaysComingAndGoingEachKeepTheirOwnSubjectAndEndOnce()
    {
        _builder.WithFile("Sequences/Slide.slsequence", Slide).Build();
        SequencePlayer player = _builder.Direction.Sequences;
        Sequence slide = Find("Sequences/Slide.slsequence");
        Entity[] gates = new Entity[12];
        SequenceHandle[] plays = new SequenceHandle[gates.Length];
        for (int i = 0; i < gates.Length; i++)
        {
            gates[i] = _builder.AddEntity(Vector3.Zero);
            plays[i] = player.Play(slide, gates[i]);
        }

        for (int i = 0; i < gates.Length; i += 3)
        {
            player.Stop(plays[i]);
        }

        _builder.Run(0.5f);
        Entity late = _builder.AddEntity(Vector3.Zero);
        SequenceHandle again = player.Play(slide, late);
        int ends = 0;
        int stops = 0;
        for (int frame = 0; frame < 90; frame++)
        {
            _builder.Run();
            ReadOnlySpan<SequenceEvent> events = player.Events;
            for (int e = 0; e < events.Length; e++)
            {
                if (events[e].Type == SequenceEventType.Ended)
                {
                    ends++;
                }

                if (events[e].Type == SequenceEventType.Stopped)
                {
                    stops++;
                }
            }

            if (frame == 0)
            {
                player.Count.Should().Be(9);
            }
        }

        ends.Should().Be(9);
        stops.Should().Be(0);
        player.Count.Should().Be(0);
        player.IsPlaying(plays[0]).Should().BeFalse();
        player.IsPlaying(again).Should().BeFalse();
        for (int i = 0; i < gates.Length; i++)
        {
            float x = _builder.Game.Transforms.GetLocal(gates[i]).Position.X;
            if (i % 3 == 0)
            {
                x.Should().Be(0);
            }
            else
            {
                x.Should().Be(10);
            }
        }

        _builder.Game.Transforms.GetLocal(late).Position.X.Should().Be(10);
    }

    [Fact]
    public void MarksAreToldOnceEachAsTheyArePassedAndTheEndIsTold()
    {
        _builder.WithFile("Sequences/Slide.slsequence", Slide).Build();
        Entity gate = _builder.AddEntity(Vector3.Zero);
        SequencePlayer player = _builder.Direction.Sequences;
        Tag door = _builder.Tag("Cue.Door");
        int doors = 0;
        int ends = 0;

        player.Play(Find("Sequences/Slide.slsequence"), gate);
        for (int i = 0; i < 60; i++)
        {
            _builder.Run();
            ReadOnlySpan<SequenceEvent> events = player.Events;
            for (int e = 0; e < events.Length; e++)
            {
                if (events[e].Type == SequenceEventType.Marked && events[e].Mark == door)
                {
                    doors++;
                    events[e].Subject.Should().Be(gate);
                }

                if (events[e].Type == SequenceEventType.Ended)
                {
                    ends++;
                }
            }
        }

        doors.Should().Be(1);
        ends.Should().Be(1);
    }

    [Fact]
    public void ATracksTimeCurveSlowsItAndItsOwnSubjectIsWhoseValueItSets()
    {
        string slow = """
            { "tracks": [ { "target": "Track.Position.Y", "subject": "00000000000000a1",
                "time": { "keys": [ { "time": 0, "value": 0, "ease": "linear" }, { "time": 2, "value": 1, "ease": "linear" } ] },
                "value": { "keys": [ { "time": 0, "value": 0, "ease": "linear" }, { "time": 1, "value": 4, "ease": "linear" } ] } } ] }
            """;
        _builder.WithScene(Yard).WithFile("Sequences/Slow.slsequence", slow).Build();
        Entity gate = _builder.Find("00000000000000a1");
        Entity other = _builder.AddEntity(Vector3.Zero);

        SequenceHandle play = _builder.Direction.Sequences.Play(Find("Sequences/Slow.slsequence"), other);
        _builder.Run(1);

        _builder.Game.Transforms.GetLocal(gate).Position.Y.Should().BeApproximately(2, 1e-3f, "a second of the sequence is half a second of the track");
        _builder.Game.Transforms.GetLocal(other).Position.Y.Should().Be(0);
        _builder.Direction.Sequences.GetTime(play).Should().BeApproximately(1, 1e-4f);
        Find("Sequences/Slow.slsequence").Duration.Should().Be(2, "the end is the last key of its tracks' time");
    }

    [Fact]
    public void ASkippableSequenceSkipsToItsEndTellingTheMarksItPassesAndAnotherDoesNot()
    {
        string fixedOne = Slide.Replace("\"skippable\": true", "\"skippable\": false");
        _builder.WithFile("Sequences/Slide.slsequence", Slide).WithFile("Sequences/Fixed.slsequence", fixedOne).Build();
        Entity gate = _builder.AddEntity(Vector3.Zero);
        Entity post = _builder.AddEntity(Vector3.Zero);
        SequencePlayer player = _builder.Direction.Sequences;
        SequenceHandle skipped = player.Play(Find("Sequences/Slide.slsequence"), gate);
        SequenceHandle kept = player.Play(Find("Sequences/Fixed.slsequence"), post);
        _builder.Run(0.1f);

        player.Skip(skipped).Should().BeTrue();
        player.Skip(kept).Should().BeFalse();
        float skippedTo = _builder.Game.Transforms.GetLocal(gate).Position.X;
        bool over = !player.IsPlaying(skipped);
        _builder.Run();

        skippedTo.Should().Be(10, "a skip takes effect at once, and is told by the next update");
        over.Should().BeTrue();
        player.IsPlaying(kept).Should().BeTrue();
        int marks = 0;
        bool told = false;
        ReadOnlySpan<SequenceEvent> events = player.Events;
        for (int e = 0; e < events.Length; e++)
        {
            if (events[e].Type == SequenceEventType.Marked)
            {
                marks++;
            }

            if (events[e].Type == SequenceEventType.Skipped)
            {
                told = true;
            }
        }

        marks.Should().Be(2, "what hangs on a mark still happens when the sequence is skipped");
        told.Should().BeTrue();
    }

    [Fact]
    public void AStoppedSequenceLeavesItsValuesWhereTheyAre()
    {
        _builder.WithFile("Sequences/Slide.slsequence", Slide).Build();
        Entity gate = _builder.AddEntity(Vector3.Zero);
        SequencePlayer player = _builder.Direction.Sequences;
        SequenceHandle play = player.Play(Find("Sequences/Slide.slsequence"), gate);
        _builder.Run(0.5f);

        player.Stop(play);
        _builder.Run(0.5f);

        player.IsPlaying(play).Should().BeFalse();
        _builder.Game.Transforms.GetLocal(gate).Position.X.Should().BeApproximately(5, 1e-3f);
    }

    [Fact]
    public void TargetsOfOtherCodeAreToldTheirValuesAndMarks()
    {
        string tested = Slide.Replace("Track.Position.X", "Track.Test");
        _builder.WithFile("Sequences/Tested.slsequence", tested).Build();
        Entity subject = _builder.AddEntity(Vector3.Zero);
        TestTarget target = new TestTarget();
        _builder.Direction.Targets.Register(_builder.Tag("Track.Test"), target);

        _builder.Direction.Sequences.Play(Find("Sequences/Tested.slsequence"), subject);
        _builder.Run(0.5f);

        target.Subject.Should().Be(subject);
        target.Value.Should().BeApproximately(5, 1e-3f);
        target.Marks.Should().Be(1);
    }

    [Fact]
    public void TheBuiltInTargetsReachTheCamerasTools()
    {
        string moves = """
            { "tracks": [
                { "target": "Track.Camera.Zoom", "value": { "keys": [ { "time": 0, "value": 2, "ease": "constant" } ] } },
                { "target": "Track.Boom.Yaw", "value": { "keys": [ { "time": 0, "value": 45, "ease": "constant" } ] } },
                { "target": "Track.Boom.Pitch", "value": { "keys": [ { "time": 0, "value": 10, "ease": "constant" } ] } },
                { "target": "Track.Boom.Length", "value": { "keys": [ { "time": 0, "value": 7, "ease": "constant" } ] } } ],
              "duration": 1 }
            """;
        _builder.WithFile("Sequences/Moves.slsequence", moves).Build();
        Entity camera = _builder.AddEntity(Vector3.Zero);
        CameraDescription lens = CameraDescription.Of(CameraProjection.Perspective(50, 0.1f, 100));
        _builder.Direction.Cameras.Add(camera, in lens);
        BoomDescription boom = BoomDescription.Of();
        _builder.Direction.Booms.Add(camera, in boom);

        _builder.Direction.Sequences.Play(Find("Sequences/Moves.slsequence"), camera);
        _builder.Run();

        _builder.Direction.Cameras.GetZoom(camera).Should().Be(2);
        _builder.Direction.Booms.GetYaw(camera).Should().Be(45);
        _builder.Direction.Booms.GetPitch(camera).Should().Be(10);
        _builder.Direction.Booms.GetLength(camera).Should().Be(7);
    }

    [Fact]
    public void APlayIsSavedAndLaidBackWhereItWas()
    {
        _builder.WithScene(Yard).WithFile("Sequences/Slide.slsequence", Slide).Build();
        SequencePlayer player = _builder.Direction.Sequences;
        player.Play(Find("Sequences/Slide.slsequence"), _builder.Find("00000000000000a1"));
        _builder.Run(0.5f);

        _builder.Save();
        _builder.Run(0.3f);
        _builder.Load();

        player.Count.Should().Be(1);
        Entity gate = _builder.Find("00000000000000a1");
        _builder.Game.Transforms.GetLocal(gate).Position.X.Should().BeApproximately(5.2f, 1e-3f, "it was saved at the end of the frame after half a second");
    }

    [Fact]
    public void ASequenceThatCantBeReadIsToldOnceAndPlaysNothing()
    {
        _builder.Build();

        Sequence? missing = _builder.Direction.Library.FindSequence("Sequences/None.slsequence");
        _builder.Direction.Library.FindSequence("Sequences/None.slsequence");

        missing.Should().BeNull();
        _builder.CountWarnings().Should().Be(1);
    }

    private Sequence Find(string path)
    {
        Sequence? sequence = _builder.Direction.Library.FindSequence(path);
        sequence.Should().NotBeNull(_builder.LogText());
        return sequence!;
    }

    private sealed class TestTarget : SequenceTarget
    {
        public Entity Subject;
        public float Value;
        public int Marks;

        public override void Set(Entity subject, float value)
        {
            Subject = subject;
            Value = value;
        }

        public override void Mark(Entity subject, Tag mark)
        {
            Marks++;
        }
    }

    [Theory]
    [InlineData("\"duration\": 1e60, \"tracks\": []", "duration", 0)]
    [InlineData("\"duration\": 100000, \"tracks\": []", "longer than a day", Sequence.MostSeconds)]
    [InlineData("\"tracks\": [ { \"target\": \"Track.Position.X\", \"value\": { \"keys\": [ { \"time\": 0, \"value\": 0 }, { \"time\": 1e60, \"value\": 1 } ] } } ]", "'s key has no time", 0)]
    [InlineData("\"tracks\": [ { \"target\": \"Track.Position.X\", \"value\": { \"keys\": [ { \"time\": 1, \"value\": 1e60 } ] } } ]", "'s key has no time", 0)]
    [InlineData("\"tracks\": [ { \"target\": \"Track.Position.X\", \"marks\": [ { \"time\": 1e60, \"mark\": \"Cue.Door\" } ] } ]", "'s mark has no time", 0)]
    public void ASequenceEndsWhateverItsFileSays(string body, string problem, float seconds)
    {
        _builder.WithFile("Sequences/Long.slsequence", "{ " + body + " }").Build();

        Sequence sequence = Find("Sequences/Long.slsequence");

        sequence.Duration.Should().Be(seconds);
        _builder.LogText().Should().Contain(problem);
    }

    [Theory]
    [InlineData("Case.slsequence", """
        { "duration": 2, "skippable": true, "tracks": [ { "target": "Track.Position.X", "subject": "00000000000000a1", "time": { "keys": [ { "time": 0, "value": 0 } ] },
          "value": { "keys": [ { "time": 0, "value": 1, "ease": "free", "in": 1, "out": 1 } ] }, "marks": [ { "time": 1, "mark": "Cue.Door" } ] } ] }
        """)]
    [InlineData("Case.slflare", """
        { "ghosts": [ { "scale": 1, "color": [1, 1, 1] } ], "chromaShift": 0.1, "haloRadius": 0.4, "glareIntensity": 0.2, "centerColor": [1, 1, 1] }
        """)]
    public void NoWrongValueInADirectionFilePassesUntold(string path, string sample)
    {
        SweepResult result = Sweep.Run(sample, item => ReadsWithAWord(path, item), TimeSpan.FromSeconds(10));

        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Should().BeEmpty(result.ToString());
    }

    private static bool ReadsWithAWord(string path, SweepCase item)
    {
        using DirectionManagerTestsBuilder builder = new DirectionManagerTestsBuilder().WithFile(path, item.Json);
        builder.Build();
        if (path.EndsWith(".slflare", StringComparison.Ordinal))
        {
            builder.Direction.Library.FindFlare(path);
        }
        else
        {
            builder.Direction.Library.FindSequence(path);
        }

        return builder.CountWarnings() > 0;
    }
}
