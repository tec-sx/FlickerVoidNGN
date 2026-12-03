using FlickerVoid.Engine.Graphics.Textures;
using FlickerVoid.Tools.Builder.Textures;

namespace FlickerVoid.Tools.Builder.Tests.Textures;

public sealed class TextureCacheTests : IDisposable
{
    private readonly TextureCacheTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void ReadsAnImageItCompressedBeforeInsteadOfCompressingItAgain()
    {
        byte[] red = TextureCacheTestsBuilder.Solid(255, 0, 0);
        DdsImage first = _builder.Build().Compress(red, 4, 4, PixelFormat.Bc7UNormSrgb);
        TextureCache later = _builder.Build();

        DdsImage again = later.Compress(red, 4, 4, PixelFormat.Bc7UNormSrgb);

        later.Hits.Should().Be(1);
        again.Data.Should().Equal(first.Data);
        again.MipLevels.Should().Be(first.MipLevels);
    }

    [Fact]
    public void CompressesAnotherImageOrFormatAnew()
    {
        TextureCache cache = _builder.Build();
        byte[] red = TextureCacheTestsBuilder.Solid(255, 0, 0);
        byte[] blue = TextureCacheTestsBuilder.Solid(0, 0, 255);

        cache.Compress(red, 4, 4, PixelFormat.Bc7UNormSrgb);
        cache.Compress(blue, 4, 4, PixelFormat.Bc7UNormSrgb);
        cache.Compress(red, 4, 4, PixelFormat.Bc7UNorm);

        cache.Hits.Should().Be(0);
        _builder.CountEntries().Should().Be(3);
    }
}
