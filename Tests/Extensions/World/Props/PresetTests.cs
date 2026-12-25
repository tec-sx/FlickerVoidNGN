using System.Numerics;
using Straylight.Extensions.Props.Files;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Props.Tests;

public class PresetTests
{
    public static TheoryData<string> Presets()
    {
        TheoryData<string> names = new TheoryData<string>();
        string folder = Path.Combine(AppContext.BaseDirectory, "Content", PropsExtension.Folder);
        foreach (string file in Directory.GetFiles(folder, "*" + PropFile.Extension).Order())
        {
            names.Add(Path.GetFileNameWithoutExtension(file));
        }

        return names;
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryPresetStandsWhereItIsPutAndTellsNothing(string name)
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset(name).Build();
        builder.Extension.Check(builder.Game, PropsExtension.Folder + name + PropFile.Extension).Should().BeTrue();

        // Woken, a loose one settles where it stood instead of tipping or sinking.
        if ((builder.Props.GetFlags(builder.Prop) & PropFlags.Loose) != 0)
        {
            builder.Physics.Wake(builder.Prop);
        }

        builder.Run(3);

        builder.LogText().Should().BeEmpty();
        builder.Place.Y.Should().BeApproximately(0, 0.03f);
        new Vector2(builder.Place.X, builder.Place.Z).Length().Should().BeLessThan(0.05f, "it stands");
        Vector3 up = Vector3.Transform(Vector3.UnitY, builder.Game.Transforms.GetWorldRotation(builder.Prop));
        up.Y.Should().BeGreaterThan(0.99f);
        builder.Props.GetMass(builder.Prop).Should().BeInRange(0.02f, 200);
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryPresetThatBreaksFallsToPiecesThatSettleAndMends(string name)
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset(name).Build();
        Entity prop = builder.Prop;
        if (builder.Props.GetFile(prop).Break is null)
        {
            builder.Props.Break(prop, Vector3.Zero, 5, Entity.None).Should().BeFalse();
            return;
        }

        builder.Props.Break(prop, new Vector3(0, 0.1f, 0), 5, Entity.None).Should().BeTrue();
        builder.Run(0.2f);
        int count = builder.Props.Pieces.Get(prop).Length;
        count.Should().BeInRange(2, PropFile.MostPieces + 8);
        builder.Run(6);

        foreach (Entity piece in builder.Props.Pieces.Get(prop))
        {
            Vector3 lies = builder.Game.Transforms.GetWorldPosition(piece);
            lies.Y.Should().BeInRange(-0.05f, 2);
            lies.Length().Should().BeLessThan(8);
        }

        builder.LogText().Should().BeEmpty();
        builder.Props.Mend(prop);
        builder.Run();
        builder.Props.Pieces.Count.Should().Be(0);
        (builder.Props.GetFlags(prop) & PropFlags.Broken).Should().Be(PropFlags.None);
    }

    [Theory]
    [MemberData(nameof(Presets))]
    public void EveryPresetWrittenIsReadAsTheSameProp(string name)
    {
        using PropTableTestsBuilder builder = new PropTableTestsBuilder().WithFloor().WithPreset(name).Build();
        PropFile file = builder.Props.GetFile(builder.Prop);

        string text = PropFileWriter.Write(file, builder.Props.Matter);
        builder.Files.Add("Copy.slprop", text);
        PropFile copy = builder.Extension.Library.Find("Copy.slprop")!;

        builder.LogText().Should().BeEmpty();
        PropFileWriter.Write(copy, builder.Props.Matter).Should().Be(text);
        copy.Should().BeEquivalentTo(file, like => like.ComparingByMembers<PropVariant>().Excluding(it => it.Path).Excluding(it => it.Parts).Using<float>(near => near.Subject.Should().BeApproximately(near.Expectation, 0.0001f)).WhenTypeIs<float>());
        copy.Parts.Length.Should().Be(file.Parts.Length);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            PropPart was = file.Parts[i];
            PropPart now = copy.Parts[i];
            (now.Id, now.Name, now.ShapeType, now.Look, now.Matter, now.Parent, now.IsSolid, now.Joint.Type).Should().Be((was.Id, was.Name, was.ShapeType, was.Look, was.Matter, was.Parent, was.IsSolid, was.Joint.Type));
            now.Joint.Max.Should().BeApproximately(was.Joint.Max, 0.0001f);
            now.Shape.Points.Length.Should().Be(was.Shape.Points.Length);
            for (int point = 0; point < was.Shape.Points.Length; point++)
            {
                Vector3 there = Vector3.Transform(was.Shape.Points[point], was.Place);
                Vector3.Distance(Vector3.Transform(now.Shape.Points[point], now.Place), there).Should().BeLessThan(0.0002f);
            }
        }
    }
}
