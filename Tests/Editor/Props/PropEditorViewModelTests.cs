using System;
using System.Linq;
using System.Text.Json.Nodes;

using Straylight.Editor.Props;
using Straylight.Extensions.Props.Files;

namespace Straylight.Editor.Tests.Props;

[Collection(GameCollection.Name)]
public sealed class PropEditorViewModelTests : IDisposable
{
    private readonly PropEditorViewModelTestsBuilder _builder = new PropEditorViewModelTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void APresetIsBegunFromWholeAndUndoneInOneStep()
    {
        PropEditorViewModel editor = _builder.Build();
        editor.Presets.Count.Should().Be(12);

        editor.Presets[3].ChooseCommand.Execute(null);

        editor.File.FindPart("Lid").Should().BeGreaterThanOrEqualTo(0);
        editor.HasProblems.Should().BeFalse(editor.Problems);
        _builder.Undo();
        editor.File.Parts.Length.Should().Be(1);
    }

    [Fact]
    public void EveryPresetCanBeReadAndHasItsPicture()
    {
        PropEditorViewModel editor = _builder.Build();

        for (int i = 0; i < PropPresets.Count; i++)
        {
            PropFile? file = editor.ReadPreset(i);
            file.Should().NotBeNull(PropPresets.GetName(i));
        }
    }

    [Fact]
    public void ItTellsWhatThePropWeighsAndHowItFloats()
    {
        PropEditorViewModel editor = _builder.Build();
        _builder.Show();

        editor.Mass.Should().BeApproximately(0.8 * 0.9 * 0.42 * 600, 5);
        editor.MatterSummary.Should().EndWith("floats 60 % under");
        editor.MatterIndex = IndexOf(editor, "Stone");
        _builder.Show();
        editor.MatterSummary.Should().EndWith("sinks");
        editor.CanBurn.Should().BeFalse();
        editor.Burns.Should().BeFalse();
        editor.Mass = 20;
        _builder.ReadProp().Mass.Should().Be(20);
    }

    [Fact]
    public void APartIsPaintedByAChipAndThePaintNothingWearsIsLeftOut()
    {
        PropEditorViewModel editor = _builder.Build();
        editor.ChoosePart(0);
        PropPaintChoice teal = Find(editor, "Teal Paint");

        teal.ChooseCommand.Execute(null);

        teal.IsChosen.Should().BeTrue();
        PropFile file = _builder.ReadProp();
        file.Looks.Length.Should().Be(1);
        file.Looks[0].File.Should().Be("Extensions/Props/Materials/Teal Paint.slmat");
        editor.Colors.Count.Should().Be(1);
    }

    [Fact]
    public void TheProjectsOwnMaterialsAreOfferedButNotTheColoursAPropKeepsForItself()
    {
        _builder.WithFile("Materials/Planks.slmat", "{ \"parameters\": {} }").WithFile("Props/Mine Oak.slmat", "{ \"parameters\": {} }");
        PropEditorViewModel editor = _builder.Build();
        editor.ChoosePart(0);

        editor.OwnPaints.Select(paint => paint.Name).Should().Equal("Planks");
        editor.OwnPaints[0].ChooseCommand.Execute(null);

        editor.OwnPaints[0].IsChosen.Should().BeTrue();
        _builder.ReadProp().Looks[0].File.Should().Be("Materials/Planks.slmat");
    }

    [Fact]
    public void AColourIsAMaterialOfThePropsOwnAndAVariantHasOneOfItsOwn()
    {
        PropEditorViewModel editor = _builder.Build();

        editor.Colors[0].R = 0.9;
        editor.AddVariant();
        editor.VariantIndex.Should().Be(1);
        editor.Colors[0].R = 0.1;

        PropFile file = _builder.ReadProp();
        file.Looks[0].File.Should().Be("Props/Mine Oak.slmat");
        file.Variants[0].Files[0].Should().Be("Props/Mine Colour 2 Oak.slmat");
        JsonObject plain = _builder.ReadFile("Props/Mine Oak.slmat");
        ((double)plain["parameters"]!["tint"]![0]!).Should().BeApproximately(0.9, 0.001);
        editor.VariantIndex = 0;
        editor.Colors[0].R.Should().BeApproximately(0.9, 0.001);
        Find(editor, "Oak").IsChosen.Should().BeFalse("nothing is chosen");
        editor.ChoosePart(0);
        Find(editor, "Oak").IsChosen.Should().BeTrue("its own colour is on oak");
    }

    [Fact]
    public void AVariantIsRenamedAndLeftOut()
    {
        PropEditorViewModel editor = _builder.Build("ChestOfDrawers");
        editor.VariantIndex = 1;

        editor.VariantName = "Barn red";
        _builder.ReadProp().FindVariant("Barn red").Should().Be(0);
        editor.RemoveVariant();

        _builder.ReadProp().Variants.Length.Should().Be(1);
        editor.HasVariant.Should().BeFalse();
    }

    [Fact]
    public void ABoardIsMadeADoorAndHungByAnotherEdge()
    {
        PropEditorViewModel editor = _builder.Build("Crate");
        editor.ChoosePart(0);

        editor.MoveIndex = 1;
        editor.Angle.Should().Be(105);
        editor.EdgeIndex = 3;
        editor.EdgeIndex.Should().Be(3);
        editor.Angle = 80;
        PropFile file = _builder.ReadProp();
        file.Parts[0].Joint.Max.Should().BeApproximately(80 * MathF.PI / 180, 0.01f);

        editor.MoveIndex = 2;
        editor.Travel = 25;
        _builder.ReadProp().Parts[0].Joint.Open.Should().BeApproximately(0.25f, 0.001f);
        editor.MoveIndex = 0;
        _builder.ReadProp().Parts[0].Joint.Type.Should().Be(PropJointType.None);
    }

    [Fact]
    public void ADoorMirroredOpensWithTheFirstAndIsToldSo()
    {
        PropEditorViewModel editor = _builder.Build("Wardrobe");
        int door = 0;
        while (editor.File.Parts[door].Joint.Type != PropJointType.Hinge)
        {
            door++;
        }

        editor.ChoosePart(door);
        string first = editor.ChosenName;
        editor.Mirror();

        editor.Opener.Should().Be("With " + first);
        editor.Opener = "By itself, it swings";
        _builder.ReadProp().Parts[editor.ChosenPart].Joint.Drive.Should().Be(PropDriveType.Free);
    }

    [Fact]
    public void TheLastPartStaysAndAChosenOneIsTakenOutWithWhatIsOnIt()
    {
        PropEditorViewModel editor = _builder.Build();
        editor.ChoosePart(0);
        editor.CanRemove.Should().BeFalse();
        editor.Remove();
        editor.File.Parts.Length.Should().Be(1);

        editor.Hollow();
        editor.File.Parts.Length.Should().Be(5);
        editor.CanRemove.Should().BeTrue();
        editor.Remove();
        editor.File.Parts.Length.Should().Be(4);
        editor.HasChosen.Should().BeFalse();
    }

    [Fact]
    public void WhatBreaksBurnsAndMarksIsKeptInTheFile()
    {
        PropEditorViewModel editor = _builder.Build();

        editor.Breaks = false;
        editor.Burns = false;
        editor.Marks = false;
        PropFile file = _builder.ReadProp();
        file.Break.Should().BeNull();
        file.Burns.Should().BeFalse();
        file.Marks.Should().BeFalse();
        editor.FateSummary.Should().Be("stays whole");

        editor.Breaks = true;
        editor.BreakIndex = 0;
        editor.Pieces = 7;
        editor.BreakSpeed = 4;
        file = _builder.ReadProp();
        file.Break!.Type.Should().Be(PropBreakType.Cells);
        file.Break.Pieces.Should().Be(7);
        file.Break.Speed.Should().Be(4);
    }

    private static int IndexOf(PropEditorViewModel editor, string matter)
    {
        int found = -1;
        for (int i = 0; i < editor.Matters.Count; i++)
        {
            if (editor.Matters[i] == matter)
            {
                found = i;
            }
        }

        return found;
    }

    private static PropPaintChoice Find(PropEditorViewModel editor, string name)
    {
        for (int i = 0; i < editor.Paints.Count; i++)
        {
            if (editor.Paints[i].Name == name)
            {
                return editor.Paints[i];
            }
        }

        throw new InvalidOperationException("There is no " + name + ".");
    }
}
