using System;
using System.Buffers.Binary;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Pipelines;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Tests.Pipelines;

public sealed class ShaderLibraryTests : IDisposable
{
    private const uint SpirvMagic = 0x07230203;

    private readonly ShaderLibraryTestsBuilder _builder = new ShaderLibraryTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsAnEngineShaderTheContentBuildMade()
    {
        ShaderLibrary shaders = _builder.Build();

        ShaderBytecode vertex = shaders.Load("Scene", "VertexMain");

        vertex.EntryPoint.Should().Be("VertexMain");
        uint magic = BinaryPrimitives.ReadUInt32LittleEndian(vertex.Code);
        magic.Should().Be(SpirvMagic);
    }

    [Fact]
    public void ReadsAShaderFromAnyFolderItIsGiven()
    {
        byte[] code = new byte[] { 0x03, 0x02, 0x23, 0x07, 1, 2, 3, 4 };
        _builder.Files.Add("Game/Shaders/Water.PixelMain.spv", code);
        ShaderLibrary shaders = _builder.Build("Game/Shaders");

        ShaderBytecode pixel = shaders.Load("Water", "PixelMain");

        pixel.Code.Should().Equal(code);
        shaders.Contains("Water", "PixelMain").Should().BeTrue();
        shaders.Contains("Water", "VertexMain").Should().BeFalse();
    }

    [Fact]
    public void NamesTheMissingFileAndTheContentBuild()
    {
        ShaderLibrary shaders = _builder.Build();

        Action load = () => shaders.Load("Nothing", "VertexMain");

        load.Should().Throw<ResourceException>()
            .Where(exception => exception.Path == "Engine/Rendering/Nothing.VertexMain.spv")
            .WithMessage("*content build*");
    }
}
