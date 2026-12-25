using System.Numerics;
using Straylight.Engine.Graphics.Scene;
using Straylight.Extensions.Props.Breaking;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Graphics.Volumes;

namespace Straylight.Extensions.Props.Tests.Breaking;

public class PropMarksTests
{
    private const string Dust = PropsExtension.Folder + "Materials/Dust Mark.slmat";
    private const string Block = "{ \"matter\": \"Wood\", \"looks\": [{ \"name\": \"Oak\", \"file\": \"Extensions/Props/Materials/Oak.slmat\" }], \"parts\": [{ \"id\": 1, \"box\": [0.2, 0.1, 0.1], \"look\": \"Oak\" }], \"break\": {} }";

    [Fact]
    public void WhatBreaksLeavesItsDustOnTheGroundUnderIt()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithProp("Block.slprop", new Vector3(3, 1, -2));
        builder.Files.Add("Block.slprop", Block);
        builder.Build();

        builder.Props.Break(builder.Prop, new Vector3(3, 1, -2), 8, Entity.None).Should().BeTrue();

        Entity mark = builder.Game.Graphics!.Decals.Entities.ToArray().Should().ContainSingle().Subject;
        DecalDescription decal = builder.Game.Graphics.Decals.Get(mark);
        decal.Material!.Name.Should().Be(Dust);
        decal.Size.X.Should().BeApproximately(0.4f, 0.001f, "it flew twice as wide as the block is");
        decal.Size.Y.Should().Be(decal.Size.X);
        Vector3.Distance(builder.Game.Transforms.GetWorldPosition(mark), new Vector3(3, 0, -2)).Should().BeLessThan(0.01f);
        Vector3 up = Vector3.Transform(Vector3.UnitZ, builder.Game.Transforms.GetWorldRotation(mark));
        up.Y.Should().BeGreaterThan(0.999f, "it lies on the floor");
    }

    [Fact]
    public void HighOverTheGroundNothingIsLeft()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithProp("Block.slprop", new Vector3(0, 3, 0));
        builder.Files.Add("Block.slprop", Block);
        builder.Build();

        builder.Props.Break(builder.Prop, new Vector3(0, 3, 0), 8, Entity.None).Should().BeTrue();

        builder.Game.Graphics!.Decals.Count.Should().Be(0);
    }

    [Fact]
    public void WhatBurnsOutLeavesItsSootUnderItsDust()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithProp("Block.slprop");
        builder.Files.Add("Block.slprop", Block);
        builder.Build();
        builder.Game.Graphics!.MainView.Enabled = false;

        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeTrue();
        builder.Run(builder.Props.Elements.GetBurn(builder.Prop) + 0.1f);

        List<string> names = new List<string>();
        foreach (Entity mark in builder.Game.Graphics.Decals.Entities)
        {
            names.Add(builder.Game.Graphics.Decals.Get(mark).Material!.Name);
        }

        names.Should().Equal(PropsExtension.ScorchMaterial, Dust);
    }

    [Theory]
    [InlineData(0.2f, 1)]
    [InlineData(2, 4)]
    public void TheSootReachesPastWhatBurntButNoMoreThanAMetre(float width, float expected)
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithProp("Block.slprop");
        builder.Files.Add("Block.slprop", Block.Replace("0.2, 0.1, 0.1", FormattableString.Invariant($"{width}, 0.1, 0.1")));
        builder.Build();
        builder.Props.Elements.Ignite(builder.Prop, Entity.None).Should().BeTrue();

        builder.Props.Get(builder.Prop).Burn = 0.001f;
        builder.Run();

        Entity soot = builder.Game.Graphics!.Decals.Entities[0];
        DecalDescription decal = builder.Game.Graphics.Decals.Get(soot);
        decal.Material!.Name.Should().Be(PropsExtension.ScorchMaterial);
        decal.Size.X.Should().BeApproximately(expected, 0.001f);
    }

    [Fact]
    public void AMarkGoesWithTheGroundItLiesOn()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithPreset("Crate").Build();
        builder.Props.Break(builder.Prop, Vector3.Zero, 8, Entity.None).Should().BeTrue();
        builder.Game.Graphics!.Decals.Count.Should().Be(1);

        builder.Game.Entities.Destroy(builder.Find("0000000000000001"));
        builder.Run();

        builder.Game.Graphics.Decals.Count.Should().Be(0);
    }

    [Fact]
    public void PastTheMostTheOldestIsTakenForTheNewestWhichLiesOnTop()
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().Drawn().WithFloor().WithPreset("Crate").Build();
        PropFile file = builder.Props.GetFile(builder.Prop);

        for (int i = 0; i < PropMarks.Most + 3; i++)
        {
            builder.Props.Marks.Add(file, Dust, new Vector3(i, 0.1f, 0), 1);
        }

        builder.Run();
        DecalInstances rows = builder.Game.Graphics!.GetScene(RenderLayers.World).Decals;
        rows.Count.Should().Be(PropMarks.Most);
        List<float> places = Enumerable.Range(0, rows.Count).OrderBy(row => rows.Added[row]).Select(row => MathF.Round(rows.X[row])).ToList();
        places.Should().Equal(Enumerable.Range(3, PropMarks.Most).Select(place => (float)place), "a decal added later lies on top");
    }
}
