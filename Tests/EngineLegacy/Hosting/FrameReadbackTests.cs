using System.Numerics;

using FlickerVoid.EngineLegacy.Graphics.Commands;
using FlickerVoid.EngineLegacy.Graphics.Textures;

namespace FlickerVoid.EngineLegacy.Hosting.Tests;

public sealed class FrameReadbackTests : IDisposable
{
    private readonly FrameReadbackTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void HandsTheFrameOverOnceItsCommandListComesRoundAgain()
    {
        FrameReadback readback = _builder.Build();
        ScenePicture? taken = null;
        ICommandList first = _builder.Begin(0);
        _builder.Clear(first, new Vector4(1, 0, 0, 1));
        readback.Copy(first, _builder.Frame, 0, picture => taken = picture);
        _builder.DrawOver(first);
        _builder.Submit(first);
        bool takenAtOnce = taken is not null;
        ICommandList second = _builder.Begin(1);
        _builder.Clear(second, new Vector4(0, 1, 0, 1));
        _builder.Submit(second);
        bool takenByTheNextFrame = taken is not null;

        ICommandList again = _builder.Begin(0);
        _builder.Submit(again);

        takenAtOnce.Should().BeFalse();
        takenByTheNextFrame.Should().BeFalse();
        taken.Should().NotBeNull();
        taken!.Width.Should().Be(FrameReadbackTestsBuilder.Width);
        taken.Height.Should().Be(FrameReadbackTestsBuilder.Height);
        taken.Format.Should().Be(PixelFormat.Bgra8UNormSrgb);
        taken.RowPitch.Should().BeGreaterThanOrEqualTo(FrameReadbackTestsBuilder.Width * 4);
        int last = ((FrameReadbackTestsBuilder.Height - 1) * taken.RowPitch) + ((FrameReadbackTestsBuilder.Width - 1) * 4);
        taken.Pixels[last..(last + 4)].Should().Equal(0, 0, 255, 255);
    }

    [Fact]
    public void HandsOverEveryCopyLeftOnceTheDeviceIsIdle()
    {
        FrameReadback readback = _builder.Build();
        List<ScenePicture> taken = [];
        ICommandList commands = _builder.Begin(1);
        _builder.Clear(commands, new Vector4(0, 0, 1, 1));
        readback.Copy(commands, _builder.Frame, 1, taken.Add);
        _builder.Submit(commands);
        _builder.WaitIdle();

        readback.FinishAll();
        readback.FinishAll();

        taken.Should().ContainSingle();
        taken[0].Pixels[..4].Should().Equal(255, 0, 0, 255);
    }
}
