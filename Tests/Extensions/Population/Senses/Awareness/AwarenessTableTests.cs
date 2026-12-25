using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Tests.Awareness;

/// <summary>What people come to notice by sight, how sure they grow, how they calm, lose, remember and forget.</summary>
public sealed class AwarenessTableTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void OneInFullLightRightBeforeItIsKnownInItsNoticeSecondsByStages()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 0.5f));

        _builder.Run(1.3f);
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Suspicious);
        _builder.Run(0.5f);

        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Sure);
        _builder.Told.Select(e => e.Stage).Should().Equal(AwarenessType.Curious, AwarenessType.Suspicious, AwarenessType.Sure);
        _builder.Told[2].IsFirst.Should().BeTrue();
    }

    [Fact]
    public void AtHalfTheRangeItTakesTwiceAsLongAndAtTheRangeForever()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity half = _builder.Player(new Vector3(0, 0, 5));
        Entity far = _builder.Player(new Vector3(0.5f, 0, 9.9f));

        _builder.Run(2.8f);
        _builder.Awareness.GetStage(keeper, half).Should().Be(AwarenessType.Suspicious);
        _builder.Run(0.4f);

        _builder.Awareness.GetStage(keeper, half).Should().Be(AwarenessType.Sure);
        _builder.Awareness.TryGet(keeper, far, out _).Should().BeFalse();
    }

    [Fact]
    public void InDimLightItIsSuspectedButNeverKnownUntilNear()
    {
        _builder.WithLight(0.3f).Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        AwarenessTable awareness = _builder.Awareness;
        _builder.Run(12);

        awareness.GetStage(keeper, player).Should().Be(AwarenessType.Suspicious);
        _builder.Mind(keeper, player).Level.Should().BeApproximately(AwarenessTable.MostUnsure, 1e-4f);

        _builder.Senses.Settings.Clear = 0.2f;
        _builder.Run(0.5f);
        awareness.GetStage(keeper, player).Should().Be(AwarenessType.Sure);
    }

    [Fact]
    public void InTheDarkNothingIsNoticedButWithinTheNearRange()
    {
        _builder.WithLight(0.05f).Build();
        PerceiverDescription eyes = SensesExtensionTestsBuilder.Eyes();
        eyes.NearRange = 1.2f;
        SensesDescription senses = SensesDescription.Default();
        Entity keeper = _builder.Keeper(Vector3.Zero, in eyes, in senses);
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        _builder.Run(5);
        _builder.Awareness.TryGet(keeper, player, out _).Should().BeFalse();

        _builder.Put(player, new Vector3(0, 0, -1));
        _builder.Run(4);
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Sure);
    }

    [Fact]
    public void AtTheEdgeOfTheViewItGrowsSureAsMuchSlower()
    {
        _builder.Build();
        SensesDescription senses = SensesDescription.Default();
        PerceiverDescription eyes = SensesExtensionTestsBuilder.Eyes();
        Entity keeper = _builder.Keeper(Vector3.Zero, in eyes, in senses);
        Entity ahead = _builder.Player(new Vector3(0, 0, 4));
        Entity aside = _builder.Player(new Vector3(4, 0, 0.1f));
        _builder.Run(1);

        float share = _builder.Mind(keeper, aside).Level / _builder.Mind(keeper, ahead).Level;
        share.Should().BeApproximately(0.5f, 0.02f);
    }

    [Fact]
    public void AScreenAcrossTheLineDimsWhatItLetsThrough()
    {
        _builder.WithScene("""
            { "entities": [ { "id": "0000000000000001", "transform": { "position": [0, 1.6, 2] }, "sightScreen": { "size": [2, 2, 0.1], "passes": 0.5 } } ] }
            """).Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity behind = _builder.Player(new Vector3(0, 0, 4));
        Entity beside = _builder.Player(new Vector3(3.9f, 0, 1));
        _builder.Run(0.5f);

        AwarenessRecord dimmed = _builder.Mind(keeper, behind);
        AwarenessRecord clear = _builder.Mind(keeper, beside);
        (dimmed.Strength / clear.Strength).Should().BeApproximately(0.5f, 0.02f);
    }

    [Fact]
    public void FogTakesItsShareOfTheWayThroughIt()
    {
        _builder.WithScene("""
            { "entities": [ { "id": "0000000000000001", "transform": { "position": [0, 1.6, 2.5] }, "volume": { "shape": "box", "size": [4, 2, 2] },
              "fog": { "density": 0.5 } } ] }
            """).Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 5));
        _builder.Run(0.5f);

        _builder.Mind(keeper, player).Strength.Should().BeApproximately(0.5f * MathF.Exp(-1), 0.01f);
    }

    [Fact]
    public void AHoodKeepsOneUnknownFromAfar()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1 }, "wear": [ { "tag": "Worn.Hood", "knownWithin": 3 } ] }""").Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 4));
        _builder.Game.EntityTags.Grant(player, _builder.Tag("Worn.Hood"));
        _builder.Run(10);
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Suspicious);

        _builder.Put(player, new Vector3(0, 0, 2.5f));
        _builder.Run(0.5f);
        _builder.Awareness.GetStage(keeper, player).Should().Be(AwarenessType.Sure);
    }

    [Fact]
    public void OutOfSightTheLevelHoldsThenFallsThroughEveryStageAndTheLastPlaceStays()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(3);
        _builder.Told.Clear();

        _builder.Put(player, new Vector3(0, 0, -20));
        _builder.Run(1.9f);
        _builder.Mind(keeper, player).Level.Should().BeApproximately(1, 1e-3f);
        _builder.Run(1.3f);
        _builder.Told.Should().ContainSingle(e => e.Type == AwarenessEventType.Lost);
        _builder.Mind(keeper, player).Point.Should().Be(new Vector3(0, 0, 2));

        _builder.Run(20);
        _builder.Count(AwarenessEventType.Fell, AwarenessType.Suspicious).Should().Be(1);
        _builder.Count(AwarenessEventType.Fell, AwarenessType.Curious).Should().Be(1);
        _builder.Count(AwarenessEventType.Fell, AwarenessType.None).Should().Be(1);
        _builder.Told.Count(e => e.Type == AwarenessEventType.Lost).Should().Be(1);
        AwarenessRecord memory = _builder.Mind(keeper, player);
        memory.IsKnown.Should().BeTrue();
        memory.Level.Should().Be(0);
    }

    [Fact]
    public void AMemoryGoesByTheWorldsClockAndNeverByTheTimePlayed()
    {
        _builder.Build();
        _builder.Game.Clock.Speed = 0;
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(3);
        _builder.Put(player, new Vector3(0, 0, -20));
        _builder.Run(60);
        _builder.Awareness.TryGet(keeper, player, out _).Should().BeTrue();

        _builder.Game.Clock.Advance(25);
        _builder.Run(0.1f);

        _builder.Awareness.TryGet(keeper, player, out _).Should().BeFalse();
        _builder.Count(AwarenessEventType.Forgotten, AwarenessType.None).Should().Be(1);
    }

    [Fact]
    public void OneOnlySuspectedIsForgottenAtOnceItCalmed()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(0.8f);
        _builder.Put(player, new Vector3(0, 0, -20));
        _builder.Run(20);

        _builder.Awareness.TryGet(keeper, player, out _).Should().BeFalse();
    }

    [Fact]
    public void AFadeOfZeroIsNever()
    {
        _builder.Build();
        SensesDescription senses = SensesDescription.Default();
        senses.CalmSeconds = 0;
        senses.RememberHours = 0;
        PerceiverDescription eyes = SensesExtensionTestsBuilder.Eyes();
        Entity keeper = _builder.Keeper(Vector3.Zero, in eyes, in senses);
        Entity kept = _builder.Keeper(new Vector3(1, 0, 0));
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(4);
        _builder.Awareness.Keep(kept, player, true);
        _builder.Put(player, new Vector3(0, 0, -20));
        _builder.Run(30);
        _builder.Game.Clock.Advance(1000);
        _builder.Run(0.1f);

        _builder.Mind(keeper, player).Level.Should().Be(1);
        _builder.Mind(kept, player).Level.Should().Be(1);
    }

    [Fact]
    public void WhileHeldNothingRisesCalmsOrIsTold()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(0.6f);
        float level = _builder.Mind(keeper, player).Level;
        _builder.Told.Clear();

        _builder.Senses.Hold(_builder.Tag("Hold.Dialogue"), true);
        _builder.Game.Navigation.Perception.MakeNoise(Vector3.Zero, 1, Entity.None, _builder.Tag("Noise.Shout"));
        _builder.Run(5);
        _builder.Mind(keeper, player).Level.Should().Be(level);
        _builder.Told.Should().BeEmpty();
        _builder.Awareness.GetRecords(keeper).Length.Should().Be(1);

        _builder.Senses.Hold(_builder.Tag("Hold.Dialogue"), false);
        _builder.Run(0.2f);
        _builder.Mind(keeper, player).Level.Should().BeGreaterThan(level);
    }

    [Fact]
    public void ANinthSubjectTakesThePlaceOfTheWeakestThatIsNotSensed()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity[] players = new Entity[9];
        for (int i = 0; i < 8; i++)
        {
            players[i] = _builder.Player(new Vector3((i - 4) * 0.5f, 0, 2));
        }

        _builder.Run(1);
        players[8] = _builder.Player(new Vector3(0, 0, 1));
        _builder.Run(1);
        _builder.Awareness.TryGet(keeper, players[8], out _).Should().BeFalse();

        _builder.Put(players[3], new Vector3(0, 0, -20));
        _builder.Run(0.5f);
        _builder.Awareness.TryGet(keeper, players[8], out _).Should().BeTrue();
        _builder.Awareness.TryGet(keeper, players[3], out _).Should().BeFalse();
    }

    [Fact]
    public void KeenerEyesNoticeSoonerAndShutOnesNever()
    {
        _builder.Build();
        Entity keen = _builder.Keeper(Vector3.Zero);
        Entity plain = _builder.Keeper(new Vector3(0.01f, 0, 0));
        Entity asleep = _builder.Keeper(new Vector3(-0.01f, 0, 0));
        _builder.Awareness.SetAcuity(keen, 2, 1);
        _builder.Awareness.SetAcuity(asleep, 0, 0.5f);
        Entity player = _builder.Player(new Vector3(0, 0, 6));
        _builder.Run(1);

        float ratio = _builder.Mind(keen, player).Level / _builder.Mind(plain, player).Level;
        ratio.Should().BeApproximately(2, 0.02f);
        _builder.Awareness.TryGet(asleep, player, out _).Should().BeFalse();
    }

    [Fact]
    public void ADrawnWeaponIsWitnessedOnceByOneWhoIsSureAndNearEnough()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1 }, "marks": [ { "tag": "Mark.Armed", "range": 4 } ] }""").Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 5));
        _builder.Game.EntityTags.Grant(player, _builder.Tag("Mark.Armed"));
        _builder.Run(4);
        _builder.Witnessed.Should().BeEmpty();

        _builder.Put(player, new Vector3(0, 0, 3));
        _builder.Run(2);

        _builder.Witnessed.Should().ContainSingle();
        _builder.Witnessed[0].Mark.Should().Be(_builder.Tag("Mark.Armed"));
        _builder.Awareness.HasWitnessed(keeper, player, _builder.Tag("Mark")).Should().BeTrue();
    }

    [Fact]
    public void AShownActIsWitnessedWithWhatItWasDoneToAndEnds()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1 }, "marks": [ { "tag": "Mark.Stealing", "range": 8 } ] }""").Build();
        _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 3));
        Entity till = _builder.Place(new Vector3(0, 0, 3.5f));
        _builder.Run(3);

        _builder.Senses.Marks.Show(player, _builder.Tag("Mark.Stealing"), till, 0.5f);
        _builder.Run(0.2f);

        _builder.Witnessed.Should().ContainSingle();
        _builder.Witnessed[0].About.Should().Be(till);
        _builder.Game.EntityTags.Has(player, _builder.Tag("Mark.Stealing")).Should().BeTrue();
        _builder.Run(0.5f);
        _builder.Game.EntityTags.Has(player, _builder.Tag("Mark.Stealing")).Should().BeFalse();
    }

    [Fact]
    public void HoldersComeWithTheHighestLevelFirst()
    {
        _builder.Build();
        Entity far = _builder.Keeper(new Vector3(0, 0, -5));
        Entity near = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 1));
        _builder.Run(1);
        AwarenessRecord[] holders = new AwarenessRecord[4];

        _builder.Awareness.GetHolders(player, holders).Should().Be(2);

        holders[0].Perceiver.Should().Be(near);
        holders[1].Perceiver.Should().Be(far);
        _builder.Awareness.GetHolders(player, holders.AsSpan(0, 1)).Should().Be(1);
        holders[0].Perceiver.Should().Be(near);
    }

    [Fact]
    public void ASubjectDestroyedIsInNoMind()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity player = _builder.Player(new Vector3(0, 0, 2));
        _builder.Run(1);
        _builder.Game.Entities.Destroy(player);
        _builder.Run(0.1f);

        _builder.Awareness.GetRecords(keeper).Length.Should().Be(0);
    }

    [Fact]
    public void APassAllocatesNothing()
    {
        _builder.Build();
        for (int i = 0; i < 40; i++)
        {
            _builder.Keeper(new Vector3(i % 8, 0, i / 8));
            _builder.Player(new Vector3(i % 8, 0, 3 + (i / 8)));
        }

        _builder.Run(2);

        long made = Allocations.Least(() => RunFrames(30));

        made.Should().Be(0);
    }

    private void RunFrames(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            _builder.Game.Engine.Time.Advance(TimeSpan.FromSeconds(SensesExtensionTestsBuilder.FrameSeconds));
            _builder.Game.RunFrame();
        }
    }
}
