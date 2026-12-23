using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Probing;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses.Tests.Probing;

/// <summary>What would be noticed where nobody is, by the rules that somebody there is noticed by.</summary>
public sealed class NoticeProbeTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(1f, 3f, AwarenessType.Sure)]
    [InlineData(1f, 6f, AwarenessType.Sure)]
    [InlineData(0.4f, 5f, AwarenessType.Suspicious)]
    [InlineData(0.05f, 5f, AwarenessType.None)]
    public void ItSaysOfAPlaceWhatComesOfOneWhoStandsThere(float light, float away, AwarenessType stage)
    {
        _builder.WithLight(light).Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        _builder.Run(0.1f);
        Notice notice = Look(keeper, new Vector3(0, 0, away));

        Entity player = _builder.Player(new Vector3(0, 0, away));
        _builder.Run(10);

        AwarenessRecord record = _builder.Mind(keeper, player);
        notice.Stage.Should().Be(stage);
        record.Stage.Should().Be(stage);
        notice.Seen.Should().BeApproximately(record.Strength, 0.001f);
        notice.Light.Should().BeApproximately(light, 0.01f);
    }

    [Fact]
    public void BehindTheBackBeyondTheRangeAndBehindAWallNothingIsSeen()
    {
        _builder.Build();
        PerceiverDescription eyes = SensesExtensionTestsBuilder.Eyes();
        eyes.NearRange = 1;
        SensesDescription senses = SensesDescription.Default();
        Entity keeper = _builder.Keeper(Vector3.Zero, in eyes, in senses);
        _builder.Wall(new Vector3(3, 1, 3), new Vector3(1, 2, 0.1f));
        _builder.Frame();

        Look(keeper, new Vector3(0, 0, -4)).IsInView.Should().BeFalse();
        Look(keeper, new Vector3(0, 0, 11)).IsInView.Should().BeFalse();
        Notice hidden = Look(keeper, new Vector3(4, 0, 4));
        hidden.IsInView.Should().BeTrue();
        hidden.IsHidden.Should().BeTrue();
        hidden.Seen.Should().Be(0);
        Look(keeper, new Vector3(0, 0, -0.5f)).Seen.Should().BeGreaterThan(0, "that near it is noticed all round");
    }

    [Fact]
    public void AHoodKeepsItFromBeingKnownAndSaysSo()
    {
        _builder.WithSettings("""{ "settings": { "stillSight": 1 }, "wear": [ { "tag": "Worn.Hood", "sight": 1, "knownWithin": 3 } ] }""").Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        _builder.Frame();
        StandIn hooded = new StandIn();
        hooded.Height = 1.6f;
        hooded.Wears = 1;

        _builder.Senses.Probe.Begin();
        Notice far = _builder.Senses.Probe.Look(keeper, new Vector3(0, 0, 5), in hooded);
        Notice near = _builder.Senses.Probe.Look(keeper, new Vector3(0, 0, 2.5f), in hooded);

        far.Stage.Should().Be(AwarenessType.Suspicious);
        far.IsMasked.Should().BeTrue();
        near.Stage.Should().Be(AwarenessType.Sure);
        near.IsMasked.Should().BeFalse();
    }

    [Fact]
    public void ItsStepsAreHeardByTheWayTheyHaveToGoAndOneWhoStandsMakesNone()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        _builder.Frame();
        StandIn walking = new StandIn();
        walking.Height = 1.6f;
        walking.Speed = _builder.Senses.Settings.WalkSpeed;
        StandIn still = walking;
        still.Speed = 0;

        _builder.Senses.Probe.Begin();
        Notice heard = new Notice();
        _builder.Senses.Probe.Listen(keeper, new Vector3(0, 0, -3), in walking, ref heard);
        Notice silent = new Notice();
        _builder.Senses.Probe.Listen(keeper, new Vector3(0, 0, -3), in still, ref silent);

        float way = Vector3.Distance(new Vector3(0, 0, -3), new Vector3(0, 1.6f, 0));
        heard.Way.Should().BeApproximately(way, 0.01f);
        heard.Heard.Should().BeApproximately(1 - (way / 5), 0.01f);
        heard.StepLevel.Should().BeApproximately(heard.Heard * 0.15f, 0.001f);
        silent.Heard.Should().Be(0);
    }

    private Notice Look(Entity keeper, Vector3 place)
    {
        StandIn standing = new StandIn();
        standing.Height = 1.6f;
        _builder.Senses.Probe.Begin();
        return _builder.Senses.Probe.Look(keeper, place, in standing);
    }
}
