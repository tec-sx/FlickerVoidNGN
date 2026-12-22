using Straylight.Engine.Managers.Graphics.Buffers;
using Straylight.Engine.Managers.Graphics.Commands;
using Straylight.Engine.Managers.Graphics.Devices;

namespace Straylight.Engine.Managers.Graphics.Tests.Buffers;

public sealed class BufferPoolTests : IDisposable
{
    private readonly GraphicsDeviceTestsBuilder _builder = new GraphicsDeviceTestsBuilder();
    private readonly GraphicsDevice _device;
    private readonly BufferPool _pool;

    public BufferPoolTests()
    {
        _device = _builder.Build();
        _pool = new BufferPool(_device, BufferUsage.ShaderRead | BufferUsage.CopyDestination, 1 << 20, "Test");
    }

    public void Dispose()
    {
        _pool.Dispose();
        _device.Dispose();
        _builder.Dispose();
    }

    [Fact]
    public void PiecesLieApartInOneBuffer()
    {
        BufferRange first = _pool.Take(100);
        BufferRange second = _pool.Take(100);

        second.Buffer.Should().BeSameAs(first.Buffer);
        first.Start.Should().Be(0);
        second.Start.Should().Be(128, "a piece starts on a multiple of 32 bytes");
        second.Size.Should().Be(100);
        _pool.PageCount.Should().Be(1);
    }

    [Fact]
    public void AFullPageIsFollowedByOneOfTwiceItsSize()
    {
        BufferRange first = _pool.Take(1 << 20);
        BufferRange second = _pool.Take(32);

        second.Buffer.Should().NotBeSameAs(first.Buffer);
        second.Buffer!.Description.Size.Should().Be(2 << 20);
        _pool.PageCount.Should().Be(2);
    }

    [Fact]
    public void APieceLargerThanTheLargestPageHasAPageOfItsSize()
    {
        BufferRange piece = _pool.Take(BufferPool.LargestPage + 4);

        piece.Buffer!.Description.Size.Should().Be(BufferPool.LargestPage + 32);
        piece.Start.Should().Be(0);
    }

    [Fact]
    public void APieceGivenBackIsFreeOnceTheListsThatMayReadItHaveRun()
    {
        BufferRange kept = _pool.Take(64);
        BufferRange first = _pool.Take(64);
        using CommandList reading = _device.CreateCommandList();
        reading.Begin();

        _pool.Give(first);
        BufferRange meanwhile = _pool.Take(64);
        reading.End();
        _device.Submit(reading);
        _device.WaitIdle();
        BufferRange after = _pool.Take(64);

        meanwhile.Start.Should().NotBe(first.Start).And.NotBe(kept.Start);
        after.Start.Should().Be(first.Start);
        after.Buffer.Should().BeSameAs(first.Buffer);
    }

    [Fact]
    public void AnEmptyPageIsLetGoUnlessItIsTheLast()
    {
        BufferRange first = _pool.Take(1 << 20);
        BufferRange second = _pool.Take(32);

        _pool.Give(second);
        _pool.Give(first);
        _device.WaitIdle();
        BufferRange third = _pool.Take(32);

        _pool.PageCount.Should().Be(1);
        third.Start.Should().Be(0);
    }
}
