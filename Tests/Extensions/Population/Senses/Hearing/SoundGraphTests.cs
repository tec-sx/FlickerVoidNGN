using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Hearing;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Senses.Tests.Hearing;

/// <summary>How far sounds go, through rooms and doors, and what drowns them.</summary>
public sealed class SoundGraphTests : IDisposable
{
    private readonly SensesExtensionTestsBuilder _builder = new SensesExtensionTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void InTheOpenAWallBetweenDoublesTheWay()
    {
        _builder.Build();
        _builder.Frame();
        SoundGraph sounds = _builder.Senses.Sounds;
        sounds.GetPath(Vector3.Zero, new Vector3(0, 0, 4)).Should().BeApproximately(4, 1e-4f);

        _builder.Wall(new Vector3(0, 0, 2), new Vector3(1, 1, 0.1f));
        _builder.Frame();

        sounds.GetPath(Vector3.Zero, new Vector3(0, 0, 4)).Should().BeApproximately(8, 1e-4f);
    }

    [Fact]
    public void BetweenRoomsItGoesThroughTheDoorAndAShutOneCostsMore()
    {
        BuildTwoRooms();
        Vector3 from = new Vector3(-2, 1, 0);
        Vector3 to = new Vector3(2, 1, 0);
        SoundGraph sounds = _builder.Senses.Sounds;
        Entity door = AddPortal(new Vector3(0, 1, 3), 4, 1);
        float way = 2 * MathF.Sqrt(13);

        sounds.GetPath(from, to).Should().BeApproximately(way, 1e-3f);

        sounds.SetOpen(door, 0);
        sounds.GetPath(from, to).Should().BeApproximately(way + 4, 1e-3f);

        sounds.SetOpen(door, 0.5f);
        sounds.GetPath(from, to).Should().BeApproximately(way + 2, 1e-3f);
    }

    [Fact]
    public void WithNoDoorItGoesThroughTheWallThreeTimesAsLong()
    {
        BuildTwoRooms();

        _builder.Senses.Sounds.GetPath(new Vector3(-2, 1, 0), new Vector3(2, 1, 0)).Should().BeApproximately(12, 1e-3f);
    }

    [Fact]
    public void ItTakesTheShorterOfTwoWaysRound()
    {
        BuildTwoRooms();
        AddPortal(new Vector3(0, 1, 3), 8, 1);
        AddPortal(new Vector3(0, 1, 1), 8, 1);

        _builder.Senses.Sounds.GetPath(new Vector3(-2, 1, 0), new Vector3(2, 1, 0)).Should().BeApproximately(2 * MathF.Sqrt(5), 1e-3f);
    }

    [Fact]
    public void ADoorsLeafTurnedHalfARadianIsOpen()
    {
        BuildTwoRooms();
        Entity leaf = _builder.Place(new Vector3(0, 1, 3));
        SoundPortalDescription description = new SoundPortalDescription();
        description.ClosedLoss = 8;
        description.Leaf = _builder.Game.Names.GetId(leaf);
        Entity portal = _builder.Place(new Vector3(0, 1, 3));
        _builder.Senses.Sounds.AddPortal(portal, in description);
        _builder.Senses.Sounds.GetOpen(portal).Should().Be(0);

        _builder.Game.Transforms.SetWorld(leaf, new Vector3(0, 1, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.25f));
        _builder.Senses.Sounds.GetOpen(portal).Should().BeApproximately(0.5f, 0.01f);
        _builder.Game.Transforms.SetWorld(leaf, new Vector3(0, 1, 3), Quaternion.CreateFromAxisAngle(Vector3.UnitY, 0.6f));
        _builder.Senses.Sounds.GetOpen(portal).Should().Be(1);
    }

    [Fact]
    public void ANoiseIsHeardByHowFarItHasToGoAndNeverTellsWhoForSure()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(new Vector3(0, -1.6f, 0));
        Entity behind = _builder.Player(new Vector3(0, 0, -5));

        MakeNoise(new Vector3(0, 0, -5), 1, behind, "Noise.Step");
        AwarenessRecord record = _builder.Mind(keeper, behind);
        record.Level.Should().BeApproximately(0.5f * 0.15f, 1e-3f);
        record.Sense.Should().Be(SenseType.Hearing);

        for (int i = 0; i < 12; i++)
        {
            MakeNoise(new Vector3(0, 0, -5), 1, behind, "Noise.Shout");
        }

        _builder.Awareness.GetStage(keeper, behind).Should().Be(AwarenessType.Suspicious);
        _builder.Mind(keeper, behind).Point.Should().Be(new Vector3(0, 0, -5));
    }

    [Fact]
    public void ANoiseNobodyIsKnownToHaveMadeIsKeptByItsKind()
    {
        _builder.Build();
        Entity keeper = _builder.Keeper(new Vector3(0, -1.6f, 0));

        MakeNoise(new Vector3(0, 0, 1), 1, Entity.None, "Noise.Fall");
        MakeNoise(new Vector3(0, 0, 2), 1, Entity.None, "Noise.Fall");
        MakeNoise(new Vector3(0, 0, 2), 1, Entity.None, "Noise.Door");

        ReadOnlySpan<AwarenessRecord> records = _builder.Awareness.GetRecords(keeper);
        records.Length.Should().Be(2);
        records[0].Kind.Should().Be(_builder.Tag("Noise.Fall"));
        records[0].Point.Should().Be(new Vector3(0, 0, 2));
        records[0].Stage.Should().Be(AwarenessType.Suspicious);
    }

    [Fact]
    public void AMaskDrownsMostOfWhatIsHeardBesideIt()
    {
        _builder.Build();
        Entity band = _builder.Place(Vector3.Zero);
        SoundGraph sounds = _builder.Senses.Sounds;
        sounds.AddMask(band, 0.8f, 10, false);

        sounds.GetFloor(Vector3.Zero).Should().BeApproximately(0.8f, 1e-5f);
        sounds.GetFloor(new Vector3(5, 0, 0)).Should().BeApproximately(0.4f, 1e-5f);
        sounds.GetFloor(new Vector3(12, 0, 0)).Should().Be(0);
    }

    [Fact]
    public void AMaskThatCountsWhilePlayingDrownsNothingOnceItIsSilent()
    {
        _builder.WithSound().Build();
        Entity band = _builder.Place(new Vector3(1, 0, 0));
        _builder.Senses.Sounds.AddMask(band, 0.8f, 10, true);
        float silent = _builder.Senses.Sounds.GetFloor(Vector3.Zero);
        _builder.Game.Audio!.Emitters.Add(band, "Band.slsound", false);
        float still = _builder.Senses.Sounds.GetFloor(Vector3.Zero);
        _builder.Senses.Sounds.AddMask(band, 0.8f, 10, false);

        silent.Should().Be(0, "it has no emitter to play on");
        still.Should().Be(0);
        _builder.Senses.Sounds.GetFloor(Vector3.Zero).Should().BeApproximately(0.72f, 0.001f);
    }

    [Fact]
    public void AMaskThatCountsWhilePlayingDrownsAsLongAsItPlays()
    {
        _builder.WithFile("Band.slsound", """{ "sounds": [ "Band.ogg" ] }""").WithSound().Build();
        Entity band = _builder.Place(new Vector3(1, 0, 0));
        _builder.Game.Entities.SetActive(band, false);
        _builder.Game.Audio!.Emitters.Add(band, "Band.slsound", true);
        _builder.Senses.Sounds.AddMask(band, 0.8f, 10, true);

        _builder.Senses.Sounds.GetFloor(Vector3.Zero).Should().BeApproximately(0.72f, 0.001f);
    }

    [Fact]
    public void AWalkerStepsEveryStrideLouderAsItRunsAndQuieterAsItSneaks()
    {
        _builder.WithSettings("""{ "wear": [ { "tag": "Worn.Boots", "noise": 2 } ], "grounds": [ { "tag": "Surface.Gravel", "noise": 1.5 } ] }""").Build();
        Entity floor = _builder.Wall(new Vector3(0, -0.1f, 0), new Vector3(20, 0.1f, 20));
        Entity walker = _builder.Place(Vector3.Zero);
        StepDescription description = StepDescription.Default();
        _builder.Senses.Steps.Add(walker, in description);
        _builder.Run(1);
        _builder.Steps.Should().BeEmpty();

        _builder.Walk(walker, new Vector3(1.4f, 0, 0), 1.1f);
        _builder.Steps.Should().HaveCount(2);
        _builder.Steps[0].Loudness.Should().BeApproximately(0.5f, 0.01f);
        _builder.Walk(walker, new Vector3(2.8f, 0, 0), 0.5f);
        _builder.Steps[^1].Loudness.Should().BeApproximately(1, 0.01f);
        _builder.Walk(walker, new Vector3(0.7f, 0, 0), 1.1f);
        _builder.Steps[^1].Loudness.Should().BeApproximately(0.25f, 0.01f);

        _builder.Game.EntityTags.Grant(floor, _builder.Tag("Surface.Gravel"));
        _builder.Game.EntityTags.Grant(walker, _builder.Tag("Worn.Boots"));
        _builder.Walk(walker, new Vector3(1.4f, 0, 0), 1);
        _builder.Steps[^1].Loudness.Should().BeApproximately(1.5f, 0.02f);
        _builder.Steps[^1].Ground.Should().Be(_builder.Tag("Surface.Gravel"));
    }

    [Fact]
    public void ADroppedCrateIsHeardAndOneSetDownIsNot()
    {
        _builder.Build();
        _builder.Wall(new Vector3(0, -0.1f, 0), new Vector3(20, 0.1f, 20));
        Entity keeper = _builder.Keeper(new Vector3(0, 0, 3));
        AddCrate(new Vector3(0, 0.27f, -1));
        _builder.Run(1);
        _builder.Awareness.GetRecords(keeper).Length.Should().Be(0);

        AddCrate(new Vector3(2, 2, -1));
        _builder.Run(0.8f);

        ReadOnlySpan<AwarenessRecord> records = _builder.Awareness.GetRecords(keeper);
        records.Length.Should().Be(1);
        records[0].Kind.Should().Be(_builder.Tag("Noise.Fall"));
    }

    private void AddCrate(Vector3 place)
    {
        Entity crate = _builder.Place(place);
        Straylight.Framework.Physics.Shapes.ShapeHandle shape = _builder.Game.Physics.Shapes.AddBox(new Vector3(0.25f));
        Straylight.Framework.Physics.Bodies.BodyDescription body = Straylight.Framework.Physics.Bodies.BodyDescription.Of(Straylight.Framework.Physics.Bodies.BodyKindType.Dynamic, shape);
        body.Mass = 10;
        _builder.Game.Physics.AddBody(crate, body);
    }

    private void MakeNoise(Vector3 point, float loudness, Entity source, string kind)
    {
        _builder.Game.Navigation.Perception.MakeNoise(point, loudness, source, _builder.Tag(kind));
        _builder.Frame();
    }

    // Two rooms side by side that meet at x = 0.
    private void BuildTwoRooms()
    {
        _builder.Build();
        _builder.Room(new Vector3(-4, 1, 0), new Vector3(4, 2, 4));
        _builder.Room(new Vector3(4, 1, 0), new Vector3(4, 2, 4));
        _builder.Frame();
    }

    private Entity AddPortal(Vector3 place, float closedLoss, float open)
    {
        Entity portal = _builder.Place(place);
        _builder.Game.Transforms.SetWorld(portal, place, Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI / 2));
        SoundPortalDescription description = new SoundPortalDescription();
        description.ClosedLoss = closedLoss;
        description.Open = open;
        _builder.Senses.Sounds.AddPortal(portal, in description).Should().BeTrue();
        return portal;
    }
}
