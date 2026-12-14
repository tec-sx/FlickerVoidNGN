using FlickerVoid.EngineLegacy.Runtime.Saves;

using StbImageSharp;

namespace FlickerVoid.EngineLegacy.Hosting.Tests;

public sealed class SavePicturesTests : IDisposable
{
    private readonly SavePicturesTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public async Task AWrittenSaveGetsAPictureOfTheNextFrameShrunkToFit()
    {
        _builder.Build();
        _builder.Saves.Save("Slot1");

        await _builder.FrameAsync(1920, 1080, red: 200, green: 40, blue: 10);
        ImageResult picture = _builder.ReadPicture("Slot1")!;

        picture.Width.Should().Be(SavePictures.Width);
        picture.Height.Should().Be(SavePictures.Height);
        picture.Data[0].Should().BeInRange((byte)190, (byte)210);
        picture.Data[1].Should().BeInRange((byte)30, (byte)50);
        picture.Data[2].Should().BeInRange((byte)0, (byte)20);
    }

    [Fact]
    public async Task APictureKeepsTheFramesShape()
    {
        _builder.Build();
        _builder.Saves.Save("Wide");
        await _builder.FrameAsync(1920, 1200, red: 10, green: 10, blue: 10);
        _builder.Saves.Save("Small");

        await _builder.FrameAsync(320, 200, red: 10, green: 10, blue: 10);
        ImageResult wide = _builder.ReadPicture("Wide")!;
        ImageResult small = _builder.ReadPicture("Small")!;

        (wide.Width, wide.Height).Should().Be((576, 360));
        (small.Width, small.Height).Should().Be((320, 200), "a small frame isn't made larger");
    }

    [Fact]
    public async Task OnlyAWrittenSaveAsksForAPicture()
    {
        _builder.Build();
        _builder.Saves.AddBlock(new("Save.Block.Dialogue"));
        _builder.Saves.Save("Blocked");
        int askedWhileBlocked = _builder.Asked;
        _builder.Saves.RemoveBlock(new("Save.Block.Dialogue"));
        _builder.Saves.Save("Slot1");
        _builder.Saves.SaveCheckpoint();

        await _builder.FrameAsync(64, 36, red: 255, green: 255, blue: 255);

        askedWhileBlocked.Should().Be(0);
        _builder.ReadPicture("Slot1").Should().NotBeNull();
        _builder.ReadPicture("Checkpoint").Should().NotBeNull();
        _builder.ReadPicture("Blocked").Should().BeNull();
    }

    [Fact]
    public async Task ASaveWrittenAgainGetsANewPicture()
    {
        _builder.Build();
        _builder.Saves.Save("Slot1");
        await _builder.FrameAsync(64, 36, red: 255, green: 0, blue: 0);
        _builder.Saves.Save("Slot1");
        bool keptBeforeTheFrame = _builder.ReadPicture("Slot1") is not null;

        await _builder.FrameAsync(64, 36, red: 0, green: 0, blue: 255);
        ImageResult picture = _builder.ReadPicture("Slot1")!;

        keptBeforeTheFrame.Should().BeFalse();
        picture.Data[0].Should().BeLessThan(20);
        picture.Data[2].Should().BeGreaterThan(235);
    }
}
