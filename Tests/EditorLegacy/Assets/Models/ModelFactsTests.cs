using FlickerVoid.EditorLegacy.Assets.Models;

namespace FlickerVoid.EditorLegacy.Assets.Tests.Models;

public sealed class ModelFactsTests : IDisposable
{
    private readonly ModelFactsTestsBuilder _builder = new();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void CountsTheTrianglesAndThePartsWithNormals()
    {
        _builder.Model.WithPart("Body", 3).WithPart("Hat", 2);

        ModelFacts facts = _builder.Build();

        facts.Triangles.Should().Be(5);
        facts.Parts.Should().Be(2);
        facts.PartsWithNormals.Should().Be(2);
    }

    [Fact]
    public void TellsAFileWithoutNormals()
    {
        _builder.Model.WithPart("Body", 1).WithoutNormals();

        ModelFacts facts = _builder.Build();

        facts.PartsWithNormals.Should().Be(0);
    }

    [Fact]
    public void ReadsTheJointsWithoutTheirNamespaceRootFirst()
    {
        _builder.Model.WithJoints(jointNamespace: "mixamorig:");

        ModelFacts facts = _builder.Build();

        facts.Joints.Should().Equal("Hips", "Spine");
    }

    [Fact]
    public void ReadsTheTakesWithTheirLengths()
    {
        _builder.Model.WithJoints().WithTake("Walk", 0.75f).WithTake("Run", 1.5f);

        ModelFacts facts = _builder.Build();

        facts.Takes.Should().Equal(new ModelTake("Walk", 0.75f), new ModelTake("Run", 1.5f));
    }

    [Fact]
    public void ReadsTheMaterialsWithTheSizeOfTheirBaseColourPictures()
    {
        _builder.Model.WithPart("Body", 1).WithTexture();

        ModelFacts facts = _builder.Build();

        facts.Materials.Should().Equal(new ModelMaterial("Painted", 2, 1));
    }

    [Fact]
    public void CountsTheTrianglesDrawnAtEachLevelOfDetailItsNodesName()
    {
        _builder.Model.WithPart("Body", 4).WithPart("Body_LOD1", 2).WithPart("Hat", 1);

        ModelFacts facts = _builder.Build();

        facts.Levels.Should().Equal(5, 3);
        facts.Triangles.Should().Be(5);
    }
}
