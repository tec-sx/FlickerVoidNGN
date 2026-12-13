using System;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Materials;

namespace Straylight.Engine.Managers.Graphics.Tests.Materials;

public sealed class MaterialLayoutTests
{
    private const uint No = MaterialLayout.NoTexture;

    private readonly MaterialLayoutTestsBuilder _builder = new MaterialLayoutTestsBuilder();

    [Fact]
    public void PacksTheDefaultsTightlyInTheDeclaredOrderThenThePaintedModel()
    {
        uint[] values = MaterialLayout.Pack(_builder.Parameters, null, null, ReadOnlySpan<uint>.Empty);

        values.Should().Equal(Bits(0.25f), 0, 0, 0, No, No, (uint)ShadingModel.Painted, 0, 0, 0, 0);
        MaterialLayout.CountValues(_builder.Parameters).Should().Be(6);
    }

    [Fact]
    public void PacksTheMaterialsValuesOverTheDefaults()
    {
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "emissive": [1, 0.5, 0] } }""");

        uint[] values = MaterialLayout.Pack(_builder.Parameters, null, material, ReadOnlySpan<uint>.Empty);

        values.AsSpan(0, 6).ToArray().Should().Equal(Bits(0.25f), Bits(1), Bits(0.5f), 0, No, No);
    }

    [Fact]
    public void PacksATextureAsTheIndicesOfItsImageAndRelief()
    {
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "texture": "Paintings/Wall.png" } }""");

        uint[] values = MaterialLayout.Pack(_builder.Parameters, null, material, new uint[] { 7, 9 });

        values.AsSpan(4, 2).ToArray().Should().Equal(7u, 9u);
        MaterialLayout.GetTexturePaths(_builder.Parameters, null, material).Should().Equal("Paintings/Wall.png");
    }

    [Fact]
    public void NamesNoTextureForATextureSetToNull()
    {
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "texture": null } }""");

        uint[] values = MaterialLayout.Pack(_builder.Parameters, null, material, new uint[] { No, No });

        values.AsSpan(4, 2).ToArray().Should().Equal(No, No);
        MaterialLayout.GetTexturePaths(_builder.Parameters, null, material).Should().Equal(new string?[] { null });
    }

    [Fact]
    public void RefusesAParameterTheShaderDoesNotDeclare()
    {
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "glow": 1 } }""");

        Action pack = () => MaterialLayout.Pack(_builder.Parameters, null, material, ReadOnlySpan<uint>.Empty);

        pack.Should().Throw<FormatException>().WithMessage("*glow*");
    }

    [Fact]
    public void RefusesAValueOfTheWrongSize()
    {
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "emissive": 1 } }""");

        Action pack = () => MaterialLayout.Pack(_builder.Parameters, null, material, ReadOnlySpan<uint>.Empty);

        pack.Should().Throw<FormatException>().WithMessage("*emissive*3*");
    }

    [Fact]
    public void PacksAnInstanceAsTheSceneShadersThenItsMastersModelThenTheMastersOwn()
    {
        MasterFile master = MaterialLayoutTestsBuilder.Master("""
            { "shadingModel": "Metal", "parameters": [{ "name": "rust", "type": "float", "default": 0 }, { "name": "metalness", "type": "float", "default": 1 }] }
            """);
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "metalness": 0.5, "rust": 0.25 } }""");

        uint[] values = MaterialLayout.Pack(_builder.Parameters, master, material, ReadOnlySpan<uint>.Empty);

        int model = MaterialLayout.CountValues(_builder.Parameters);
        values[model].Should().Be((uint)ShadingModel.Metal);
        values.AsSpan(model + 1, 4).ToArray().Should().Equal(Bits(0.5f), 0, 0, 0);
        values.AsSpan(model + 5).ToArray().Should().Equal(Bits(0.25f), Bits(0.5f));
    }

    [Fact]
    public void PacksSkinsScatterColourThenItsWidthAsTheModelsValues()
    {
        MasterFile master = MaterialLayoutTestsBuilder.Master("""
            { "shadingModel": "Skin", "parameters": [{ "name": "scatterWidth", "type": "float", "default": 0.5 }, { "name": "scatter", "type": "color", "default": [1, 0, 0] }] }
            """);
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "scatter": [0.9, 0.3, 0.2] } }""");

        uint[] values = MaterialLayout.Pack(_builder.Parameters, master, material, ReadOnlySpan<uint>.Empty);

        int model = MaterialLayout.CountValues(_builder.Parameters);
        values.AsSpan(model + 1, 4).ToArray().Should().Equal(Bits(0.9f), Bits(0.3f), Bits(0.2f), Bits(0.5f));
    }

    [Fact]
    public void RefusesANameNeitherTheShaderNorTheMasterDeclares()
    {
        MasterFile master = MaterialLayoutTestsBuilder.Master("""{ "parameters": [{ "name": "rust", "type": "float", "default": 0 }] }""");
        MaterialFile material = MaterialLayoutTestsBuilder.Material("""{ "parameters": { "mortar": 1 } }""");

        Action pack = () => MaterialLayout.Pack(_builder.Parameters, master, material, ReadOnlySpan<uint>.Empty);

        pack.Should().Throw<FormatException>().WithMessage("*mortar*");
    }

    private static uint Bits(float value)
    {
        return BitConverter.SingleToUInt32Bits(value);
    }
}
