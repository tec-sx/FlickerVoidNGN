using System.Numerics;
using Straylight.Extensions.Props.Holding;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props.Tests;

public class PropTableTests
{
    [Fact]
    public void APropPlacedBrokenLiesInItsPiecesWithNothingToldAndIsMendedWhole()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset("Pot", default, PropTableTestsBuilder.PropId, ", \"broken\": true").Build();
        builder.Run(3);

        (builder.Props.GetFlags(builder.Prop) & PropFlags.Broken).Should().Be(PropFlags.Broken);
        builder.Told.Should().BeEmpty();
        foreach (Entity piece in builder.Props.Pieces.Get(builder.Prop).ToArray())
        {
            builder.Game.Transforms.GetWorldPosition(piece).Y.Should().BeInRange(-0.01f, 0.2f, "it fell to the floor");
        }

        builder.Write(builder.Prop).Should().Be("{\"file\":\"Extensions/Props/Pot.slprop\",\"broken\":true}");
        builder.Props.Mend(builder.Prop);
        (builder.Props.GetFlags(builder.Prop) & PropFlags.Broken).Should().Be(PropFlags.None);
        builder.Props.Pieces.Count.Should().Be(0);
    }

    [Fact]
    public void AStillPropIsAStaticBodyAndALooseOneSleepsOnItsOwnLayer()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor()
            .WithPreset("Table", new Vector3(3, 0, 0), "00000000000000c2").WithPreset("Crate").Build();
        Entity table = builder.Find("00000000000000c2");

        builder.Run(1);

        builder.Physics.GetKind(table).Should().Be(BodyKindType.Static);
        builder.Physics.GetKind(builder.Prop).Should().Be(BodyKindType.Dynamic);
        builder.Physics.GetLayer(builder.Prop).Should().Be(PhysicsLayerType.Loose);
        builder.Physics.IsAwake(builder.Prop).Should().BeFalse();
        builder.Told.Should().BeEmpty();
    }

    [Fact]
    public void APotThrownAtAWallBreaksOfTheThrowerAndOneSetDownDoesNot()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithWall(4).WithPreset("Pot").Build();
        Entity holder = builder.AddHolder(new Vector3(0, 0, 0));
        HoldDescription hold = HoldDescription.Default();
        builder.Props.Holds.Hold(holder, builder.Prop, in hold).Should().BeTrue();
        builder.Props.Holds.SetTarget(holder, new Vector3(0, 1.1f, 0), Quaternion.Identity);
        builder.Run(1.5f);
        builder.Place.Y.Should().BeApproximately(1.1f, 0.05f);
        builder.Props.Holds.SetTarget(holder, new Vector3(0, 0.01f, 0), Quaternion.Identity);
        builder.Run(1.5f);
        builder.Props.Holds.Release(holder, Vector3.Zero);
        builder.Run(1);
        builder.WasTold(PropEventType.Broke).Should().BeFalse();
        builder.WasTold(PropEventType.Dropped).Should().BeTrue();

        builder.Props.Holds.Hold(holder, builder.Prop, in hold).Should().BeTrue();
        builder.Props.Holds.SetTarget(holder, new Vector3(0, 1.1f, 0), Quaternion.Identity);
        builder.Run(1.5f);
        builder.Props.Holds.Release(holder, new Vector3(8, 1, 0));
        builder.Run(3);

        builder.WasTold(PropEventType.Thrown).Should().BeTrue();
        builder.WasTold(PropEventType.Landed).Should().BeTrue();
        PropEvent broke = builder.Told.Find(told => told.Type == PropEventType.Broke);
        broke.Who.Should().Be(holder);
        broke.Prop.Should().Be(builder.Prop);
        builder.Props.Pieces.Get(builder.Prop).Length.Should().BeGreaterThan(4);
    }

    [Fact]
    public void ACarriedThingIsStoppedByAWallAndLetGoWhenItIsKeptAway()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithWall(1).WithPreset("Crate").Build();
        Entity holder = builder.AddHolder(Vector3.Zero);
        HoldDescription hold = HoldDescription.Default();
        builder.Props.Holds.Hold(holder, builder.Prop, in hold);
        builder.Props.Holds.SetTarget(holder, new Vector3(0, 0.6f, 0), Quaternion.Identity);
        builder.Run(1);
        builder.Props.Holds.SetTarget(holder, new Vector3(2.5f, 0.6f, 0), Quaternion.Identity);
        builder.Run(1.5f);

        builder.Place.X.Should().BeLessThan(0.8f);
        builder.Props.Holds.IsHeld(builder.Prop).Should().BeFalse();
        builder.Physics.GetLayer(builder.Prop).Should().Be(PhysicsLayerType.Loose);
    }

    [Fact]
    public void ALidOpensItsWayAndShutsAgainAndAWardrobesDoorsGoTogether()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor()
            .WithPreset("Chest").WithPreset("Wardrobe", new Vector3(5, 0, 0), "00000000000000c2").Build();
        Entity chest = builder.Prop;
        Entity wardrobe = builder.Find("00000000000000c2");
        int lid = builder.Props.Parts.Find(chest, "Lid");
        int left = builder.Props.Parts.Find(wardrobe, "Door.Left");
        int right = builder.Props.Parts.Find(wardrobe, "Door.Right");

        builder.Props.Parts.Open(chest, lid, true, Entity.None).Should().BeTrue();
        builder.Props.Parts.Open(wardrobe, left, true, Entity.None).Should().BeTrue();
        builder.Run(3);

        builder.Props.Parts.GetShare(chest, lid).Should().BeApproximately(1, 0.03f);
        builder.Props.Parts.GetShare(wardrobe, left).Should().BeApproximately(1, 0.03f);
        builder.Props.Parts.GetShare(wardrobe, right).Should().BeApproximately(1, 0.03f);
        Entity door = builder.Props.Parts.GetEntity(wardrobe, left);
        Matrix4x4 world = builder.Game.Transforms.GetWorld(door);
        Vector3 edge = Vector3.Transform(new Vector3(0.5f, 0, 0), world);
        edge.Z.Should().BeGreaterThan(0.6f, "the door swings out into the room");
        builder.WasTold(PropEventType.Opened).Should().BeTrue();

        builder.Do("[{ \"type\": \"openPart\", \"open\": false }]", chest);
        builder.Run(3);

        builder.Props.Parts.GetShare(chest, lid).Should().BeApproximately(0, 0.03f);
        builder.WasTold(PropEventType.Closed).Should().BeTrue();
    }

    [Fact]
    public void ADrawerThatMeetsSomethingGoesBack()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor()
            .WithPreset("ChestOfDrawers").WithEntity("{ \"id\": \"0000000000000009\", \"name\": \"Block\", \"transform\": { \"position\": [0, 0.5, 0.85] }, \"rigidBody\": { \"shape\": { \"box\": [0.5, 0.5, 0.5] } } }").Build();
        int drawer = builder.Props.Parts.Find(builder.Prop, "Drawer.2");

        builder.Props.Parts.Open(builder.Prop, drawer, true, Entity.None);
        builder.Run(3);

        builder.Props.Parts.GetShare(builder.Prop, drawer).Should().BeApproximately(0, 0.05f);
        builder.Props.Parts.IsOpen(builder.Prop, drawer).Should().BeFalse();
    }

    [Fact]
    public void FireBurnsAsLongAsTheMatterSaysThenTheThingIsBurntAndInPieces()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset("Stool").WithPreset("Pot", new Vector3(3, 0, 0), "00000000000000c2").Build();
        Entity stool = builder.Prop;

        builder.Props.Elements.Ignite(builder.Find("00000000000000c2"), Entity.None).Should().BeFalse("clay does not burn");
        builder.Props.Elements.Ignite(stool, Entity.None).Should().BeTrue();
        float seconds = builder.Props.Elements.GetBurn(stool);
        seconds.Should().BeApproximately(16 * MathF.Sqrt(3), 1);
        builder.Run(seconds * 0.6f);
        (builder.Props.GetFlags(stool) & PropFlags.Charred).Should().Be(PropFlags.Charred);
        builder.Run(seconds * 0.5f);

        PropFlags flags = builder.Props.GetFlags(stool);
        (flags & PropFlags.Burnt).Should().Be(PropFlags.Burnt);
        (flags & PropFlags.Broken).Should().Be(PropFlags.Broken);
        builder.WasTold(PropEventType.BurntOut).Should().BeTrue();
        builder.Props.Elements.Ignite(stool, Entity.None).Should().BeFalse();
    }

    [Fact]
    public void ABurningCrateThatFallsInTheLakeGoesOutAndFloatsWhileAnIronLampSinks()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithLake()
            .WithPreset("Crate", new Vector3(0, 0.6f, 0)).WithPreset("Candle", new Vector3(5, 0.6f, 0), "00000000000000c2").Build();
        Entity candle = builder.Find("00000000000000c2");
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeTrue();
        builder.Physics.Wake(builder.Prop);
        builder.Physics.Wake(candle);
        builder.Run(6);

        builder.WasTold(PropEventType.FellIn).Should().BeTrue();
        builder.WasTold(PropEventType.Extinguished).Should().BeTrue();
        builder.Place.Y.Should().BeInRange(-0.5f, 0.1f);
        builder.Game.Transforms.GetWorldPosition(candle).Y.Should().BeLessThan(-1);
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeFalse("it is wet");
        builder.Do("[{ \"type\": \"dryProp\" }]", builder.Prop);
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeTrue();
    }

    [Fact]
    public void WaterPouredOverACratePutsItOutAndItCatchesNoFireAfter()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset("Crate").Build();
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeTrue();

        builder.Props.Elements.Douse(builder.Prop, Entity.None);

        PropFlags flags = builder.Props.GetFlags(builder.Prop);
        (flags & PropFlags.Burning).Should().Be(PropFlags.None);
        (flags & PropFlags.Wet).Should().Be(PropFlags.Wet);
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeFalse();
    }

    [Fact]
    public void APropThatLeavesNoMarkBreaksWithoutDustOnTheGround()
    {
        const string Block = "{ \"matter\": \"Wood\", \"looks\": [{ \"name\": \"Oak\", \"file\": \"Extensions/Props/Materials/Oak.slmat\" }], \"parts\": [{ \"id\": 1, \"box\": [1, 1, 1], \"look\": \"Oak\" }], \"break\": {}";
        int dusty = CountDrawnWhenBroken(Block + " }");
        int clean = CountDrawnWhenBroken(Block + ", \"marks\": false }");

        clean.Should().Be(dusty - 1);
    }

    [Fact]
    public void AWoodenBlockIsAsFarUnderWaterAsItIsHeavyAndIronSinks()
    {
        const string Block = "{ \"matter\": \"MATTER\", \"looks\": [{ \"name\": \"Oak\", \"file\": \"Extensions/Props/Materials/Oak.slmat\" }], \"parts\": [{ \"id\": 1, \"box\": [1, 1, 1], \"look\": \"Oak\" }] }";
        string wood = Block.Replace("MATTER", "Wood");
        string iron = Block.Replace("MATTER", "Iron");
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithProp("Wood.slprop").WithProp("Iron.slprop", new Vector3(5, 0, 0), "00000000000000c2");
        builder.Files.Add("Wood.slprop", wood);
        builder.Files.Add("Iron.slprop", iron);
        builder.Build();

        builder.Props.GetDraught(builder.Prop).Should().BeApproximately(0.6f, 0.01f);
        builder.Props.GetDraught(builder.Find("00000000000000c2")).Should().Be(1);
    }

    [Fact]
    public void ALampSwitchesByRuleAndGoesOutWhenItBreaksWhileItsFootStandsOn()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset("FloorLamp").Build();
        builder.Do("[{ \"type\": \"switchProp\" }]", builder.Prop);
        (builder.Props.GetFlags(builder.Prop) & PropFlags.On).Should().Be(PropFlags.None);
        builder.Do("[{ \"type\": \"switchProp\", \"on\": true }]", builder.Prop);
        (builder.Props.GetFlags(builder.Prop) & PropFlags.On).Should().Be(PropFlags.On);

        builder.Do("[{ \"type\": \"breakProp\" }]", builder.Prop);
        builder.Run(2);

        (builder.Props.GetFlags(builder.Prop) & PropFlags.On).Should().Be(PropFlags.None);
        builder.Physics.HasBody(builder.Prop).Should().BeTrue("its foot is no part that breaks");
    }

    [Fact]
    public void ASaveBringsBackWhatPlayDid()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor()
            .WithPreset("Pot").WithPreset("Crate", new Vector3(3, 0, 0), "00000000000000c2").WithPreset("Chest", new Vector3(6, 0, 0), "00000000000000c3")
            .WithPreset("Chair", new Vector3(9, 0, 0), "00000000000000c4").WithPreset("Lantern", new Vector3(12, 0, 0), "00000000000000c5").Build();
        builder.Props.Break(builder.Prop, Vector3.Zero, 4, Entity.None);
        builder.Physics.SetPlace(builder.Find("00000000000000c2"), new Vector3(3, 0.001f, 2), Quaternion.Identity);
        builder.Physics.Wake(builder.Find("00000000000000c2"));
        builder.Props.Parts.Open(builder.Find("00000000000000c3"), builder.Props.Parts.FindFirst(builder.Find("00000000000000c3")), true, Entity.None);
        builder.Props.Elements.Ignite(builder.Find("00000000000000c4"), Entity.None);
        builder.Props.SetOn(builder.Find("00000000000000c5"), false);
        builder.Run(4);
        Vector3 lies = builder.Game.Transforms.GetWorldPosition(builder.Props.Pieces.Get(builder.Prop)[2]);
        builder.Save();

        builder.Props.Mend(builder.Prop);
        builder.Physics.SetPlace(builder.Find("00000000000000c2"), new Vector3(3, 0, 8), Quaternion.Identity);
        builder.Props.Elements.Extinguish(builder.Find("00000000000000c4"), Entity.None);
        builder.Run(1);
        builder.LoadSaved();

        (builder.Props.GetFlags(builder.Prop) & PropFlags.Broken).Should().Be(PropFlags.Broken);
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(builder.Props.Pieces.Get(builder.Prop)[2]), lies).Should().BeLessThan(0.05f);
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(builder.Find("00000000000000c2")), new Vector3(3, 0, 2)).Should().BeLessThan(0.05f);
        Entity chest = builder.Find("00000000000000c3");
        builder.Props.Parts.GetShare(chest, builder.Props.Parts.FindFirst(chest)).Should().BeApproximately(1, 0.03f);
        builder.Props.Elements.GetBurn(builder.Find("00000000000000c4")).Should().BeInRange(20, 40);
        (builder.Props.GetFlags(builder.Find("00000000000000c5")) & PropFlags.On).Should().Be(PropFlags.None);
    }

    [Fact]
    public void ARowIsWrittenAsItWasPlaced()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor()
            .WithPreset("Crate", default, PropTableTestsBuilder.PropId, ", \"variant\": \"Red\", \"wear\": 0.5, \"body\": \"still\", \"broke\": [{ \"type\": \"igniteProp\" }]").Build();

        builder.Write(builder.Prop).Should().Be("{\"file\":\"Extensions/Props/Crate.slprop\",\"variant\":\"Red\",\"wear\":0.5,\"body\":\"still\",\"broke\":[{ \"type\": \"igniteProp\" }]}");
        builder.Physics.GetKind(builder.Prop).Should().Be(BodyKindType.Static);
        builder.LogText().Should().BeEmpty();
    }

    [Fact]
    public void ADraggedCartRollsAfterTheHandOnItsWheels()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset("Handcart").Build();
        Entity holder = builder.AddHolder(Vector3.Zero);
        HoldDescription hold = HoldDescription.Default();
        hold.Mode = HoldModeType.Drag;
        hold.Grip = new Vector3(0, 0.46f, 1.35f);
        builder.Props.Holds.Hold(holder, builder.Prop, in hold).Should().BeTrue();
        for (int i = 0; i < 180; i++)
        {
            builder.Props.Holds.SetTarget(holder, new Vector3(0, 0.9f, 1.4f + (i / 60f)), Quaternion.Identity);
            builder.Run();
        }

        builder.Place.Z.Should().BeInRange(2, 3.2f);
        builder.Props.Holds.IsHeld(builder.Prop).Should().BeTrue();
    }

    [Fact]
    public void PastTheBudgetTheOldestPiecesGo()
    {
        PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor();
        for (int i = 0; i < 160; i++)
        {
            builder.WithPreset("Pot", new Vector3(i % 40, 0, i / 40), (0x1000 + i).ToString("x16"));
        }

        using (builder)
        {
            builder.Build();
            foreach (Entity prop in builder.Props.Entities.ToArray())
            {
                builder.Props.Break(prop, Vector3.Zero, 3, Entity.None);
            }

            builder.Run();
            builder.Props.Pieces.Count.Should().BeInRange(1000, 1024);
            builder.Props.Pieces.Get(builder.Find("0000000000001000")).Length.Should().Be(0);
            builder.Props.Pieces.Get(builder.Find("000000000000109f")).Length.Should().BeGreaterThan(4);
        }
    }

    private static int CountDrawnWhenBroken(string prop)
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithProp("Block.slprop");
        builder.Files.Add("Block.slprop", prop);
        builder.Build();
        builder.Props.Break(builder.Prop, Vector3.Zero, 8, Entity.None).Should().BeTrue();
        builder.Run();
        return builder.Game.Graphics!.Meshes.Count;
    }
}
