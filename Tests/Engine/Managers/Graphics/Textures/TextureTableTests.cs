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

        Texture loaded = _builder.Resources.Load<Texture>("Paintings/Paper.dds");

        TextureHandle paper = loaded.Handle;
        GpuTexture texture = textures.Get(paper)!;
        texture.Description.Width.Should().Be(4);
        texture.Description.Height.Should().Be(2);
        texture.Description.Format.Should().Be(PixelFormat.Rgba8UNormSrgb);
        textures.GetIndex(paper).Should().Be(texture.BindlessIndex).And.NotBe(BindlessIndex.None);
        textures.GetName(paper).Should().Be("Paintings/Paper.dds");
        textures.Count.Should().Be(1);
        loaded.Name.Should().Be("Paintings/Paper.dds");
        loaded.Width.Should().Be(4);
        loaded.Height.Should().Be(2);
    }

    [Fact]
    public void GivesTheBuiltFilesOfAnImage()
    {
        string built = TextureTable.GetBuiltPath("Paintings/Paper.png");
        string relief = TextureTable.GetReliefPath("Paintings/Paper.png");

        built.Should().Be("Paintings/Paper.dds");
        relief.Should().Be("Paintings/Paper.relief.dds");
    }

    [Fact]
    public void GivesTheSameTextureTheNextTime()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        TextureTable textures = _builder.Build().Textures;

        Texture first = _builder.Resources.Load<Texture>("Paper.dds");
        Texture second = _builder.Resources.Load<Texture>("./Paper.dds");

        second.Should().BeSameAs(first);
        textures.Count.Should().Be(1);
    }

    [Fact]
    public void TellsWhyAFileCannotBeLoaded()
    {
        _builder.Files.Add("Broken.dds", new byte[] { 1, 2, 3, 4 });
        TextureTable textures = _builder.Build().Textures;

        Texture? missing;
        string? missingProblem;
        bool foundMissing = _builder.Resources.TryLoad<Texture>("Missing.dds", out missing, out missingProblem);
        Texture? broken;
        string? brokenProblem;
        bool foundBroken = _builder.Resources.TryLoad<Texture>("Broken.dds", out broken, out brokenProblem);
        Action load = () => _builder.Resources.Load<Texture>("Missing.dds");

        foundMissing.Should().BeFalse();
        missing.Should().BeNull();
        missingProblem.Should().Contain("Missing.dds").And.Contain("no such file");
        foundBroken.Should().BeFalse();
        broken.Should().BeNull();
        brokenProblem.Should().Contain("not a DDS file");
        load.Should().Throw<ResourceException>().Where(exception => exception.Path == "Missing.dds");
        textures.Count.Should().Be(0);
    }

    [Theory]
    [InlineData(0u, 4u, 1u)]
    [InlineData(4u, 0u, 1u)]
    [InlineData(65536u, 65536u, 1u)]
    [InlineData(0xFFFFFFC0u, 4u, 1u)]
    [InlineData(4u, 4u, 16777216u)]
    [InlineData(4u, 4u, 2000000000u)]
    public void RefusesADamagedHeaderBeforeAnythingIsMadeOnTheGpu(uint width, uint height, uint levels)
    {
        byte[] file = MakeFile(4, 4);
        BitConverter.TryWriteBytes(new Span<byte>(file, 16, 4), width);
        BitConverter.TryWriteBytes(new Span<byte>(file, 12, 4), height);
        BitConverter.TryWriteBytes(new Span<byte>(file, 28, 4), levels);
        _builder.Files.Add("Damaged.dds", file);
        GraphicsManager graphics = _builder.Build();
        int before = graphics.Device.GetInfo().Allocations;

        Texture? texture;
        string? problem;
        bool loaded = _builder.Resources.TryLoad<Texture>("Damaged.dds", out texture, out problem);

        loaded.Should().BeFalse();
        texture.Should().BeNull();
        problem.Should().StartWith("Damaged.dds:");
        graphics.Textures.Count.Should().Be(0);
        graphics.Device.GetInfo().Allocations.Should().Be(before);
    }

    [Fact]
    public void LoadsAChangedFileAgainBehindTheSameHandle()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        GraphicsManager graphics = _builder.Build();
        Texture loaded = _builder.Resources.Load<Texture>("Paper.dds");
        TextureHandle paper = loaded.Handle;

        _builder.Files.Add("Paper.dds", MakeFile(8, 4));
        _builder.Resources.NotifyChanged("Paper.dds");
        _builder.Resources.DeliverChanges();

        GpuTexture texture = graphics.Textures.Get(paper)!;
        texture.Description.Width.Should().Be(8);
        texture.Description.Height.Should().Be(4);
        graphics.Textures.GetIndex(paper).Should().Be(texture.BindlessIndex);
        _builder.Resources.Load<Texture>("Paper.dds").Should().BeSameAs(loaded);
        loaded.Width.Should().Be(8);
        loaded.Height.Should().Be(4);
    }

    [Fact]
    public void ForgetsADisposedTextureAndReadsThePlaceholderForIt()
    {
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        TextureTable textures = _builder.Build().Textures;
        Texture loaded = _builder.Resources.Load<Texture>("Paper.dds");
        TextureHandle paper = loaded.Handle;

        loaded.Dispose();
        Texture again = _builder.Resources.Load<Texture>("Paper.dds");

        loaded.IsDisposed.Should().BeTrue();
        textures.Get(paper).Should().BeNull();
        textures.GetIndex(paper).Should().Be(BindlessIndex.None);
        again.Should().NotBeSameAs(loaded);
        again.Handle.Should().NotBe(paper);
        again.Handle.Value.Index.Should().NotBe(paper.Value.Index, "a freed row waits behind 1024 others before it is given out again");
        textures.Get(again.Handle).Should().NotBeNull();
    }

    [Fact]
    public void KeepsATextureSomebodyMadeByItsName()
    {
        GraphicsManager graphics = _builder.Build();
        TextureDescription description = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        GpuTexture made = graphics.Device.CreateTexture(description);

        Texture baked = graphics.Textures.Add("Baked/Probe", made);
        TextureHandle found;
        bool known = graphics.Textures.TryFind("Baked/Probe", out found);
        Action twice = () => graphics.Textures.Add("Baked/Probe", made);

        known.Should().BeTrue();
        found.Should().Be(baked.Handle);
        graphics.Textures.Get(baked.Handle).Should().BeSameAs(made);
        baked.Width.Should().Be(2);
        twice.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void PutsNewContentsBehindATextureSomebodyMade()
    {
        GraphicsManager graphics = _builder.Build();
        TextureDescription small = new TextureDescription(2, 2, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        TextureDescription large = new TextureDescription(8, 4, PixelFormat.Rgba8UNorm, TextureUsage.ShaderRead);
        GpuTexture smaller = graphics.Device.CreateTexture(small);
        Texture baked = graphics.Textures.Add("Baked/Probe", smaller);
        GpuTexture larger = graphics.Device.CreateTexture(large);
        _builder.Files.Add("Paper.dds", MakeFile(2, 2));
        Texture paper = _builder.Resources.Load<Texture>("Paper.dds");

        graphics.Textures.Update(baked, larger);
        Action fromFile = () => graphics.Textures.Update(paper, larger);

        graphics.Textures.Get(baked.Handle).Should().BeSameAs(larger);
        baked.Width.Should().Be(8);
        baked.Height.Should().Be(4);
        fromFile.Should().Throw<ArgumentException>().WithMessage("*file*");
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

#if DEBUG
    [Fact]
    public void LoadsAFileForTheGpuOnTheMainThreadOnlyInDevelopmentBuilds()
    {
        _builder.Files.Add("Paper.dds", MakeFile(4, 2));
        _builder.Build();
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => _builder.Resources.Load<Texture>("Paper.dds")));
        other.Start();
        other.Join();

        thrown.Should().BeOfType<ResourceException>().Which.Message.Should().Contain("This is called on the main thread only.");
    }
#endif
}
