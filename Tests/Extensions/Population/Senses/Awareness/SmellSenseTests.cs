using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Tests.Awareness;

/// <summary>What a nose tells, and a hand.</summary>
public sealed class SmellSenseTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AHoundSmellsMeatBehindItInTheDarkUntilItIsSureAndAManDoesNot()
    {
        _builder.WithLight(0).Build();
        Entity hound = Nosed(Vector3.Zero, 12);
        Entity man = Nosed(new Vector3(1, 0, 0), 0);
        Entity thief = _builder.Player(new Vector3(0, 0, -4));
        _builder.Run(2);
        _builder.Awareness.GetStage(hound, thief).Should().Be(AwarenessType.None, "it carries nothing that smells");

        _builder.Game.EntityTags.Grant(thief, _builder.Tag("Scent.Meat"));
        _builder.Run(12);

        AwarenessRecord record = _builder.Mind(hound, thief);
        record.Stage.Should().Be(AwarenessType.Sure);
        record.Sense.Should().Be(SenseType.Smell);
        record.IsKnown.Should().BeTrue();
        _builder.Awareness.GetStage(man, thief).Should().Be(AwarenessType.None);
    }

    [Fact]
    public void AScentGoesTheWaySoundDoesAndFadesWithIt()
    {
        _builder.Build();
        Entity hound = Nosed(Vector3.Zero, 6);
        Entity thief = _builder.Player(new Vector3(0, 0, -4));
        _builder.Game.EntityTags.Grant(thief, _builder.Tag("Scent.Meat"));
        _builder.Run(1);
        float open = _builder.Mind(hound, thief).Strength;

        _builder.Wall(new Vector3(0, 1, -2), new Vector3(3, 2, 0.1f));
        _builder.Run(4);

        open.Should().BeApproximately(1 - (4 / 6f), 0.02f);
        _builder.Mind(hound, thief).IsSensed.Should().BeFalse("round the wall it is twice as far, and more than its nose reaches");
    }

    [Fact]
    public void OneTouchedTurnsSuspiciousOfWhereTheHandCameFrom()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(Vector3.Zero);
        Entity thief = _builder.Player(new Vector3(0, 0, -0.5f));
        _builder.Frame();
        _builder.Awareness.Touch(keeper, thief);
        _builder.Frame();

        AwarenessRecord record = _builder.Mind(keeper, thief);
        record.Sense.Should().Be(SenseType.Touch);
        record.Stage.Should().Be(AwarenessType.Suspicious);
        record.Level.Should().BeApproximately(AwarenessTable.ToldLevel, 0.01f);
        record.Point.Z.Should().BeApproximately(-0.5f, 0.001f);
        record.IsKnown.Should().BeFalse("a touch tells where, not who");
        _builder.Count(AwarenessEventType.Rose, AwarenessType.Suspicious).Should().Be(1);
    }

    private Entity Nosed(Vector3 position, float range)
    {
        SensesDescription senses = SensesDescription.Default();
        senses.SmellRange = range;
        return _builder.Keeper(position, SensesExtensionTestsBuilder.Eyes(), in senses);
    }
}
