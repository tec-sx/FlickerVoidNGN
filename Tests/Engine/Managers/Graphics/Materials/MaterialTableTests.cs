using System;
using System.Collections.Generic;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Materials;
using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Tests.Materials;

public sealed class MaterialTableTests : IDisposable
{
    private const string Wood = "Engine/Rendering/Materials/Wood.fvmat";
    private const string Surface = "Engine/Rendering/Masters/Surface.fvmaster";

    private readonly GraphicsManagerTestsBuilder _builder = new GraphicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAStarterMaterialWithItsMaster()
    {
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle wood = materials.Load(Wood);

        int master = materials.GetMaster(wood);
        master.Should().NotBe(MaterialTable.NoMaster);
        materials.GetMasterPath(master).Should().Be(Surface);
        materials.GetMasterFile(master).ShadingModel.Should().Be(ShadingModel.Painted);
        materials.GetIndex(wood).Should().NotBe(BindlessIndex.None).And.NotBe(materials.GetIndex(materials.Default));
        materials.GetFlags(wood).Should().Be(MaterialFlags.None);
        materials.GetName(wood).Should().Be(Wood);
        int tint = Offset(materials, "tint");
        ReadOnlySpan<uint> values = materials.GetValues(wood);
        values.Slice(tint, 3).ToArray().Should().Equal(Bits(0.5f), Bits(0.33f), Bits(0.2f));
        materials.Count.Should().Be(2);
    }

    [Fact]
    public void GivesTheDefaultForNoMaterial()
    {
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle none = materials.Load(null);
        MaterialHandle empty = materials.Load("");

        none.Should().Be(materials.Default);
        empty.Should().Be(materials.Default);
        materials.GetIndex(MaterialHandle.None).Should().Be(materials.GetIndex(materials.Default)).And.NotBe(BindlessIndex.None);
        materials.GetMaster(materials.Default).Should().Be(MaterialTable.NoMaster);
        materials.GetName(materials.Default).Should().BeNull();
        materials.SceneParameters.Should().NotBeEmpty();
        materials.Count.Should().Be(1);
    }

    [Fact]
    public void GivesTheSameHandleTheNextTime()
    {
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle first = materials.Load(Wood);
        MaterialHandle second = materials.Load("Engine/Rendering/./Materials/Wood.fvmat");
        MaterialHandle found;
        bool known = materials.TryFind(Wood, out found);

        second.Should().Be(first);
        known.Should().BeTrue();
        found.Should().Be(first);
        materials.Count.Should().Be(2);
    }

    [Fact]
    public void TakesWhatAMaterialLeavesFromItsParents()
    {
        _builder.Files.Add("Mine/Dark Wood.fvmat", """{ "parent": "Engine/Rendering/Materials/Wood.fvmat", "parameters": { "tint": [0.2, 0.1, 0.05] } }""");
        _builder.Files.Add("Mine/Darker Wood.fvmat", """{ "parent": "Mine/Dark Wood.fvmat", "parameters": { "specular": 0.1 } }""");
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle wood = materials.Load(Wood);
        MaterialHandle darker = materials.Load("Mine/Darker Wood.fvmat");

        int tint = Offset(materials, "tint");
        int specular = Offset(materials, "specular");
        int glossiness = Offset(materials, "glossiness");
        ReadOnlySpan<uint> values = materials.GetValues(darker);
        values.Slice(tint, 3).ToArray().Should().Equal(Bits(0.2f), Bits(0.1f), Bits(0.05f));
        values[specular].Should().Be(Bits(0.1f));
        values[glossiness].Should().Be(Bits(0.45f), "Wood sets it and neither child does");
        values.Length.Should().Be(materials.GetValues(wood).Length);
        materials.GetMaster(darker).Should().Be(materials.GetMaster(wood));
        materials.MasterCount.Should().Be(1);
    }

    [Fact]
    public void FlagsWhatThePassesDrawApart()
    {
        MaterialTable materials = _builder.Build().Materials;

        MaterialHandle wood = materials.Load(Wood);
        MaterialHandle leaves = materials.Load("Engine/Rendering/Materials/Leaves.fvmat");
        MaterialHandle window = materials.Load("Engine/Rendering/Materials/Dirty Window.fvmat");

        materials.GetFlags(wood).Should().Be(MaterialFlags.None);
        materials.GetFlags(leaves).Should().HaveFlag(MaterialFlags.Cutout);
        materials.GetFlags(window).Should().Be(MaterialFlags.Transparent | MaterialFlags.TwoSided);
        materials.MasterCount.Should().Be(3);
        materials.GetMasterFile(materials.GetMaster(window)).EntryPoint.Should().Be(MasterFile.TransparentEntryPoint);
    }

    [Fact]
    public void TellsWhyAMaterialCannotBeLoaded()
    {
        _builder.Files.Add("Loop A.fvmat", """{ "parent": "Loop B.fvmat" }""");
        _builder.Files.Add("Loop B.fvmat", """{ "parent": "Loop A.fvmat" }""");
        _builder.Files.Add("Shiny.fvmat", """{ "parent": "Engine/Rendering/Masters/Surface.fvmaster", "parameters": { "shine": 1 } }""");
        _builder.Files.Add("Lost.fvmat", """{ "parent": "Nowhere.fvmaster" }""");
        MaterialTable materials = _builder.Build().Materials;

        List<string?> problems = new List<string?>();
        List<bool> loaded = new List<bool>();
        string[] paths = new string[] { "Missing.fvmat", "Loop A.fvmat", "Shiny.fvmat", "Lost.fvmat" };
        for (int index = 0; index < paths.Length; index++)
        {
            MaterialHandle material;
            string? problem;
            bool found = materials.TryLoad(paths[index], out material, out problem);
            loaded.Add(found);
            problems.Add(problem);
            material.IsNone.Should().BeTrue();
        }

        Action load = () => materials.Load("Missing.fvmat");

        loaded.Should().AllSatisfy(found => found.Should().BeFalse());
        problems[0].Should().Contain("Missing.fvmat");
        problems[1].Should().Contain("come back to");
        problems[2].Should().Contain("'shine'");
        problems[3].Should().Contain("Nowhere.fvmaster");
        load.Should().Throw<ResourceException>();
        materials.Count.Should().Be(1);
    }

    [Fact]
    public void PacksAMaterialAgainWhenAParentChanges()
    {
        _builder.Files.Add("Base.fvmat", """{ "parent": "Engine/Rendering/Masters/Surface.fvmaster", "parameters": { "tint": [1, 0, 0] } }""");
        _builder.Files.Add("Child.fvmat", """{ "parent": "Base.fvmat" }""");
        GraphicsManager graphics = _builder.Build();
        MaterialHandle child = graphics.Materials.Load("Child.fvmat");

        _builder.Files.Change("Base.fvmat", """{ "parent": "Engine/Rendering/Masters/Surface.fvmaster", "parameters": { "tint": [0, 1, 0] } }""");
        _builder.Resources.NotifyChanged("Base.fvmat");
        _builder.Resources.DeliverChanges();

        int tint = Offset(graphics.Materials, "tint");
        graphics.Materials.GetValues(child).Slice(tint, 3).ToArray().Should().Equal(0, Bits(1), 0);
        graphics.Materials.GetName(child).Should().Be("Child.fvmat");
    }

    [Fact]
    public void PacksAMaterialAgainWhenItsTextureChanges()
    {
        _builder.Files.Add("Paper.dds", MakeTexture(2, 2));
        _builder.Files.Add("Papered.fvmat", """{ "parameters": { "texture": "Paper.png" } }""");
        GraphicsManager graphics = _builder.Build();
        MaterialHandle papered = graphics.Materials.Load("Papered.fvmat");
        TextureHandle paper = graphics.Textures.Load("Paper.png");
        int texture = Offset(graphics.Materials, "texture");
        uint before = graphics.Materials.GetValues(papered)[texture];

        _builder.Files.Add("Paper.dds", MakeTexture(8, 4));
        _builder.Resources.NotifyChanged("Paper.dds");
        _builder.Resources.DeliverChanges();

        before.Should().NotBe(MaterialLayout.NoTexture);
        ReadOnlySpan<uint> values = graphics.Materials.GetValues(papered);
        values[texture].Should().Be(graphics.Textures.GetIndex(paper));
        values[texture + 1].Should().Be(MaterialLayout.NoTexture, "the build made no relief for it");
        graphics.Materials.GetMaster(papered).Should().Be(MaterialTable.NoMaster);
    }

    [Fact]
    public void TellsThePassesWhenAMastersShaderChanges()
    {
        GraphicsManager graphics = _builder.Build();
        MaterialHandle wood = graphics.Materials.Load(Wood);
        int master = graphics.Materials.GetMaster(wood);
        int version = graphics.Materials.GetMasterVersion(master);

        _builder.Resources.NotifyChanged("Engine/Rendering/Masters/Surface.GeometryMain.spv");
        _builder.Resources.DeliverChanges();

        graphics.Materials.GetMasterVersion(master).Should().Be(version + 1);
    }

    [Fact]
    public void ForgetsAReleasedMaterialAndReadsTheDefaultForIt()
    {
        MaterialTable materials = _builder.Build().Materials;
        MaterialHandle wood = materials.Load(Wood);

        materials.Release(wood);
        MaterialHandle again = materials.Load(Wood);
        Action releaseDefault = () => materials.Release(materials.Default);
        Action releaseTwice = () => materials.Release(wood);

        materials.GetIndex(wood).Should().Be(materials.GetIndex(materials.Default));
        materials.GetName(wood).Should().BeNull();
        again.Should().NotBe(wood);
        again.Value.Index.Should().Be(wood.Value.Index, "the row is given out again, with the next generation");
        materials.GetName(again).Should().Be(Wood);
        releaseDefault.Should().Throw<ArgumentException>();
        releaseTwice.Should().Throw<ArgumentException>();
    }

    private static int Offset(MaterialTable materials, string name)
    {
        int offset = 0;
        IReadOnlyList<ShaderParameter> parameters = materials.SceneParameters;
        for (int index = 0; index < parameters.Count; index++)
        {
            if (parameters[index].Name == name)
            {
                return offset;
            }

            offset += parameters[index].Components;
        }

        throw new ArgumentException("The scene shader declares no " + name + ".", nameof(name));
    }

    private static uint Bits(float value)
    {
        return BitConverter.SingleToUInt32Bits(value);
    }

    private static byte[] MakeTexture(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        return DdsFile.Write(description, pixels);
    }
}
