using System;

using Straylight.Editor.Game;

namespace Straylight.Editor.Tests.Game;

public sealed class PaintPreviewTests : IDisposable
{
    private readonly PaintPreviewTestsBuilder _builder = new PaintPreviewTestsBuilder();

    [Fact]
    public void ALayersPictureIsAWallPaintedOverWithIt()
    {
        PaintPreview preview = _builder.Build();

        TilePicture picture = preview.DrawLayer(PaintPreviewTestsBuilder.Red)!;

        picture.Width.Should().Be(PaintPreview.TileWidth);
        picture.Height.Should().Be(PaintPreview.TileHeight);
        CountRed(picture).Should().Be(picture.Width * picture.Height);
    }

    [Fact]
    public void AStainsPictureHasTheBareWallBesideIt()
    {
        PaintPreview preview = _builder.Build();

        TilePicture picture = preview.DrawLayer(PaintPreviewTestsBuilder.Shade)!;

        int middle = picture.Width / 2;
        ReadBrightness(picture, middle, 8).Should().BeLessThan(ReadBrightness(picture, 4, picture.Height - 5) / 2, "it lies at the top of its middle and fades out below");
        ReadBrightness(picture, middle, picture.Height - 5).Should().BeGreaterThan(ReadBrightness(picture, middle, 8) * 2);
    }

    [Fact]
    public void ADecalsPictureHasItWholeInTheMiddleOfWhatItLiesOn()
    {
        PaintPreview preview = _builder.Build();

        TilePicture picture = preview.DrawDecal(PaintPreviewTestsBuilder.Red, PaintPreviewTestsBuilder.Blue, 1)!;

        int red = CountRed(picture);
        red.Should().BeInRange(picture.Height * picture.Height / 2, picture.Height * picture.Height);
        IsRed(picture, picture.Width / 2, picture.Height / 2).Should().BeTrue();
        IsRed(picture, 2, 2).Should().BeFalse();
        picture.Pixels[2].Should().BeGreaterThan(picture.Pixels[0], "it is what it lies on there");
    }

    [Fact]
    public void WhatCantBeReadHasNoPictureAndWhatItWouldLieOnIsPlasterThen()
    {
        PaintPreview preview = _builder.Build();

        preview.DrawLayer(PaintPreviewTestsBuilder.Broken).Should().BeNull();
        preview.DrawLayer("Materials/Gone.slmat").Should().BeNull();
        preview.DrawDecal("Materials/Gone.slmat", PaintPreviewTestsBuilder.Blue, 1).Should().BeNull();
        preview.DrawDecal(PaintPreviewTestsBuilder.Red, "Materials/Gone.slmat", 1).Should().NotBeNull();
    }

    [Fact]
    public void PicturesLeaveNothingInTheGame()
    {
        PaintPreview preview = _builder.Build();
        preview.DrawLayer(PaintPreviewTestsBuilder.Red);
        _builder.Scene.Game.RunFrame();
        int before = _builder.Scene.Game.Graphics!.Meshes.Count;

        preview.DrawLayer(PaintPreviewTestsBuilder.Shade);
        preview.DrawDecal(PaintPreviewTestsBuilder.Red, PaintPreviewTestsBuilder.Blue, 1);
        _builder.Scene.Game.RunFrame();

        _builder.Scene.Game.Graphics!.Meshes.Count.Should().Be(before);
        _builder.Scene.Game.Graphics.Decals.Count.Should().Be(0);
        _builder.Scene.Game.Graphics.Coats.Count.Should().Be(0);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static int CountRed(TilePicture picture)
    {
        int count = 0;
        for (int y = 0; y < picture.Height; y++)
        {
            for (int x = 0; x < picture.Width; x++)
            {
                if (IsRed(picture, x, y))
                {
                    count++;
                }
            }
        }

        return count;
    }

    private static bool IsRed(TilePicture picture, int x, int y)
    {
        int at = ((y * picture.Width) + x) * 4;
        return picture.Pixels[at] > 60 && picture.Pixels[at] > 2 * picture.Pixels[at + 2] && picture.Pixels[at + 3] == 255;
    }

    private static int ReadBrightness(TilePicture picture, int x, int y)
    {
        int at = ((y * picture.Width) + x) * 4;
        return picture.Pixels[at] + picture.Pixels[at + 1] + picture.Pixels[at + 2];
    }
}
