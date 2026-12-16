using System.Numerics;
using System.Text.Json;

using Straylight.Editor.Assets.Materials;
using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Editor.Assets.Tests.Materials;

public sealed class MaterialLineageTests : IDisposable
{
    private const string Master = """
        { "shadingModel": "Painted", "parameters": [{ "name": "mortar", "type": "float", "default": 0.25 }] }
        """;

    private static readonly ShaderParameter Wrap = MaterialLineageTestsBuilder.Parameter("wrap", ShaderParameterType.Float, "0");

    private static readonly ShaderParameter Tint = MaterialLineageTestsBuilder.Parameter("tint", ShaderParameterType.Color, "[1, 1, 1]");

    private readonly MaterialLineageTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void InheritsEachValueFromTheNearestParentSettingIt()
    {
        _builder
            .WithFile("Surface.slmat", """{ "parameters": { "wrap": 0.5, "tint": [1, 0, 0] } }""")
            .WithFile("Brick.slmat", """{ "parent": "Surface.slmat", "parameters": { "wrap": 0.25 } }""");
        MaterialFile material = MaterialLineageTestsBuilder.Material("""{ "parent": "Brick.slmat" }""");

        MaterialLineage lineage = MaterialLineage.Of(material, _builder.Library);

        lineage.Inherited["wrap"].Source.Should().Be("Brick.slmat");
        lineage.Inherited["wrap"].Value.GetSingle().Should().Be(0.25f);
        lineage.Inherited["tint"].Source.Should().Be("Surface.slmat");
        lineage.Master.Should().BeNull();
    }

    [Fact]
    public void AddsTheMastersParametersAfterTheSceneShaders()
    {
        _builder
            .WithFile("Masters/Brick.slmaster", Master)
            .WithFile("Brick.slmat", """{ "parent": "Masters/Brick.slmaster" }""");
        MaterialFile material = MaterialLineageTestsBuilder.Material("""{ "parent": "Brick.slmat" }""");

        MaterialLineage lineage = MaterialLineage.Of(material, _builder.Library);

        lineage.MasterPath.Should().Be("Masters/Brick.slmaster");
        IReadOnlyList<ShaderParameter> parameters = lineage.GetParameters([Wrap]);
        parameters.Select(parameter => parameter.Name).Should().Equal("wrap", "mortar");
    }

    [Fact]
    public void RefusesParentsThatComeBackToThemselves()
    {
        _builder
            .WithFile("A.slmat", """{ "parent": "B.slmat" }""")
            .WithFile("B.slmat", """{ "parent": "A.slmat" }""");
        MaterialFile material = MaterialLineageTestsBuilder.Material("""{ "parent": "A.slmat" }""");

        Action trace = () => MaterialLineage.Of(material, _builder.Library);

        trace.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void ShowsTheParentsValueUntilTheMaterialOverridesIt()
    {
        _builder
            .WithFile("Brick.slmat", """{ "parameters": { "tint": [1, 0, 0] } }""")
            .WithFile("Red Brick.slmat", """{ "parent": "Brick.slmat", "parameters": {} }""");
        MaterialDocument document = _builder.Open("Red Brick.slmat");
        MaterialLineage lineage = MaterialLineage.Of(document.Material, _builder.Library);
        MaterialParameterValue tint = new(document, Tint, lineage.Inherited.GetValueOrDefault("tint"));

        tint.Get().Should().Be(new Vector3(1, 0, 0));
        tint.IsOverridden.Should().BeFalse();
        tint.Source.Should().Be("Brick.slmat");

        tint.Set(new Vector3(0, 0, 1));

        tint.IsOverridden.Should().BeTrue();
        tint.Get().Should().Be(new Vector3(0, 0, 1));
    }

    [Fact]
    public void ResetsAnOverriddenValueToTheParents()
    {
        _builder
            .WithFile("Brick.slmat", """{ "parameters": { "wrap": 0.5 } }""")
            .WithFile("Red Brick.slmat", """{ "parent": "Brick.slmat", "parameters": { "wrap": 0.25 } }""");
        MaterialDocument document = _builder.Open("Red Brick.slmat");
        MaterialLineage lineage = MaterialLineage.Of(document.Material, _builder.Library);
        MaterialParameterValue wrap = new(document, Wrap, lineage.Inherited.GetValueOrDefault("wrap"));

        wrap.Reset();

        wrap.IsOverridden.Should().BeFalse();
        wrap.Get().Should().Be(0.5f);
        document.Material.Parameters.Should().NotContainKey("wrap");
    }

    [Fact]
    public void OverridesWithTheValueShown()
    {
        _builder
            .WithFile("Brick.slmat", """{ "parameters": { "wrap": 0.5 } }""")
            .WithFile("Red Brick.slmat", """{ "parent": "Brick.slmat", "parameters": {} }""");
        MaterialDocument document = _builder.Open("Red Brick.slmat");
        MaterialLineage lineage = MaterialLineage.Of(document.Material, _builder.Library);
        MaterialParameterValue wrap = new(document, Wrap, lineage.Inherited.GetValueOrDefault("wrap"));

        wrap.Override();

        document.Material.Parameters["wrap"].GetSingle().Should().Be(0.5f);
    }

    [Fact]
    public void ChangesTheParentOfTheMaterial()
    {
        _builder.WithFile("Red Brick.slmat", """{ "parameters": {} }""");
        MaterialDocument document = _builder.Open("Red Brick.slmat");
        MaterialParentValue parent = new(document);

        parent.Set("Masters/Brick.slmaster");

        document.Material.Parent.Should().Be("Masters/Brick.slmaster");
        _builder.Load("Red Brick.slmat").Parent.Should().Be("Masters/Brick.slmaster", "the edit is served unsaved");
    }
}
