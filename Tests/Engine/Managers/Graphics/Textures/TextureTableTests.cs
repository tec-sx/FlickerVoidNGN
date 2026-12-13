using System;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Resources;
using Straylight.Engine.Managers.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Managers.Graphics.Tests.Textures;

public sealed class TextureTableTests : IDisposable
{
    private readonly GraphicsManagerTestsBuilder _builder = new GraphicsManagerTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void LoadsWhatTheContentBuildMadeOfAnImage()
    {
        _builder.Files.Add("Paintings/Paper.dds", MakeFile(4, 2));
        TextureTable textures = _builder.Build().Textures;

        TextureHandle paper = textures.Load("Paintings/Paper.png");

        GpuTexture texture = textures.Get(paper)!;
        texture.Description.Width.Should().Be(4);
        texture.Description.Height.Should().Be(2);
        texture.Description.Format.Should().Be(PixelFormat.Rgba8UNormSrgb);
        textures.GetIndex(paper).Should().Be(texture.BindlessIndex).And.NotBe(BindlessIndex.None);
        textures.GetName(paper).Should().Be("Paintings/Paper.dds");
        textures.Count.Should().Be(1);
    }

    [Fact]
    public void GivesTheSameHandleTheNextTime()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        TextureTable textures = _builder.Build().Textures;

        TextureHandle first = textures.Load("Paper.png");
        TextureHandle second = textures.Load("./Paper.png");

        second.Should().Be(first);
        textures.Count.Should().Be(1);
    }

    [Fact]
    public void TellsWhyAFileCannotBeLoaded()
    {
        _builder.Files.Add("Broken.dds", new byte[] { 1, 2, 3, 4 });
        TextureTable textures = _builder.Build().Textures;

        TextureHandle missing;
        string? missingProblem;
        bool foundMissing = textures.TryLoad("Missing.png", out missing, out missingProblem);
        TextureHandle broken;
        string? brokenProblem;
        bool foundBroken = textures.TryLoad("Broken.png", out broken, out brokenProblem);
        Action load = () => textures.Load("Missing.png");

        foundMissing.Should().BeFalse();
        missing.IsNone.Should().BeTrue();
        missingProblem.Should().Contain("Missing.dds").And.Contain("content build");
        foundBroken.Should().BeFalse();
        brokenProblem.Should().Contain("not a DDS file");
        load.Should().Throw<ResourceException>().Where(exception => exception.Path == "Missing.dds");
        textures.Count.Should().Be(0);
    }

    [Fact]
    public void LoadsAReliefOnlyWhereTheBuildMadeOne()
    {
        _builder.Files.Add("Wall.dds", MakeFile(2, 2));
        _builder.Files.Add("Wall.relief.dds", MakeFile(2, 2));
        _builder.Files.Add("Floor.dds", MakeFile(2, 2));
        TextureTable textures = _builder.Build().Textures;

        TextureHandle wall = textures.LoadRelief("Wall.png");
        TextureHandle floor = textures.LoadRelief("Floor.png");

        wall.IsNone.Should().BeFalse();
        textures.GetName(wall).Should().Be("Wall.relief.dds");
        floor.IsNone.Should().BeTrue();
    }

    [Fact]
    public void LoadsAChangedFileAgainBehindTheSameHandle()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        GraphicsManager graphics = _builder.Build();
        TextureHandle paper = graphics.Textures.Load("Paper.png");

        _builder.Files.Add("Paper.dds", MakeFile(8, 4));
        _builder.Resources.NotifyChanged("Paper.dds");
        _builder.Resources.DeliverChanges();

        GpuTexture texture = graphics.Textures.Get(paper)!;
        texture.Description.Width.Should().Be(8);
        texture.Description.Height.Should().Be(4);
        graphics.Textures.GetIndex(paper).Should().Be(texture.BindlessIndex);
    }

    [Fact]
    public void ForgetsAReleasedTextureAndReadsThePlaceholderForIt()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        TextureTable textures = _builder.Build().Textures;
        TextureHandle paper = textures.Load("Paper.png");

        textures.Release(paper);
        TextureHandle again = textures.Load("Paper.png");

        textures.Get(paper).Should().BeNull();
        textures.GetIndex(paper).Should().Be(BindlessIndex.None);
        again.Should().NotBe(paper);
        again.Value.Index.Should().Be(paper.Value.Index, "the row is given out again, with the next generation");
        textures.Get(again).Should().NotBeNull();
    }

    [Fact]
    public void KeepsATextureSomebodyMadeByItsName()
    {
        GraphicsManager graphics = _builder.Build();
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        GpuTexture made = graphics.Device.CreateTexture(description);

        TextureHandle baked = graphics.Textures.Add("Baked/Probe", made);
        TextureHandle found;
        bool known = graphics.Textures.TryFind("Baked/Probe", out found);
        Action twice = () => graphics.Textures.Add("Baked/Probe", made);

        known.Should().BeTrue();
        found.Should().Be(baked);
        graphics.Textures.Get(baked).Should().BeSameAs(made);
        twice.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReadsNothingForNone()
    {
        TextureTable textures = _builder.Build().Textures;

        textures.Get(TextureHandle.None).Should().BeNull();
        textures.GetIndex(TextureHandle.None).Should().Be(BindlessIndex.None);
    }

    private static byte[] MakeFile(int width, int height)
    {
        TextureDescription description = new TextureDescription(width, height, PixelFormat.Rgba8UNormSrgb, TextureUsage.ShaderRead);
        byte[] pixels = new byte[description.GetDataSize()];
        for (int index = 0; index < pixels.Length; index++)
        {
            pixels[index] = (byte)(index * 7);
        }

        return DdsFile.Write(description, pixels);
    }
}
