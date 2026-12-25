using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

using Straylight.Editor.Assets.Materials;
using Straylight.Engine.Graphics.Materials;
using Straylight.Tools.Builder.Formats;

namespace Straylight.Editor.Assets.Tests.Materials;

public sealed class MaterialLibraryTests : IDisposable
{
    private const string Master = """{ "shadingModel": "Metal", "parameters": [{ "name": "metalness", "type": "float", "default": 1 }] }""";

    private readonly MaterialLibraryTestsBuilder _builder = new MaterialLibraryTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ReadsTheEnginesMastersFromTheBuiltContent()
    {
        _builder.WithBuilt("Engine/Rendering/Masters/Metal.slmaster", Master);
        MaterialLibrary library = _builder.Build();

        MasterFile master = library.ReadMaster("Engine/Rendering/Masters/Metal.slmaster");

        master.ShadingModel.Should().Be(ShadingModel.Metal);
        master.Parameters.Should().ContainSingle().Which.Name.Should().Be("metalness");
        library.IsProjectFile("Engine/Rendering/Masters/Metal.slmaster").Should().BeFalse();
    }

    [Fact]
    public void HoldsACopiedKitsMaterialAsTheProjectsAndAnotherKitsAsTheEngines()
    {
        string[] manifest = new string[] { "folder=Content|", "folder=Source/Handling/Content|Kits/Handling", "engine=Map/Content|Kits/Map" };
        _builder.WithFile(ContentBuildManifest.FileName, string.Join('\n', manifest));
        _builder.WithFile("Kits/Handling/Aim.slmat", """{ "parameters": {} }""");
        _builder.WithFile("Kits/Map/Pin.slmat", """{ "parameters": {} }""");
        MaterialLibrary library = _builder.Build();

        library.IsProjectFile("Kits/Handling/Aim.slmat").Should().BeTrue();
        library.IsProjectFile("Kits/Map/Pin.slmat").Should().BeFalse();
    }

    [Fact]
    public void ReadsTheProjectsMaterialWithItsUnsavedEditsBeforeTheBuiltOne()
    {
        _builder.WithFile("Brick.slmat", """{ "parameters": { "wrap": 0.5 } }""");
        _builder.WithBuilt("Brick.slmat", """{ "parameters": { "wrap": 0.1 } }""");
        MaterialLibrary library = _builder.Build();
        byte[] edited = Encoding.UTF8.GetBytes("""{ "parameters": { "wrap": 0.75 } }""");
        _builder.Content.Edit("Brick.slmat", edited);

        MaterialFile material = library.ReadMaterial("Brick.slmat");

        material.Parameters["wrap"].GetSingle().Should().Be(0.75f);
    }

    [Fact]
    public void ListsOnlyTheEnginesFilesOfTheBuiltContent()
    {
        _builder.WithBuilt("Engine/Rendering/Masters/Metal.slmaster", Master);
        _builder.WithBuilt("Materials/Old.slmat", """{ "parameters": {} }""");
        MaterialLibrary library = _builder.Build();

        List<string> masters = library.FindBuilt(MasterFile.Extension);
        List<string> materials = library.FindBuilt(MaterialFile.Extension);

        masters.Should().Equal("Engine/Rendering/Masters/Metal.slmaster");
        materials.Should().BeEmpty("a material the project no longer has stays out");
    }

    [Fact]
    public void ReadsTheSceneShadersParametersFromItsBuiltFile()
    {
        string json = """{ "parameters": [{ "name": "tint", "type": "color", "default": [1, 1, 1], "components": 3 }] }""";
        _builder.WithBuilt(MaterialLibrary.SceneParametersPath, json);
        MaterialLibrary library = _builder.Build();

        List<ShaderParameter> parameters = library.ReadSceneParameters();

        parameters.Should().ContainSingle().Which.Type.Should().Be(ShaderParameterType.Color);
    }

    [Fact]
    public void RefusesAFileNeitherHas()
    {
        MaterialLibrary library = _builder.Build();

        Action read = () => library.ReadMaterial("Missing.slmat");

        read.Should().Throw<FileNotFoundException>();
    }
}
