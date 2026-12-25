using System;
using System.Collections.Generic;

using Straylight.Editor.Game;

namespace Straylight.Editor.Tests.Game;

[Collection(GameCollection.Name)]
public sealed class PlantPreviewTests : IDisposable
{
    private const string Round = "{ \"habit\": \"round\" }";

    private readonly PlantPreviewTestsBuilder _builder = new PlantPreviewTestsBuilder();

    [Fact]
    public void ADrawersTileIsDrawnWhileAPlantIsOpen()
    {
        PlantPreview open = _builder.Build();
        PlantPreview tiles = _builder.Build();
        List<string> problems = new List<string>();

        open.DrawText(Round, problems, 0.5f, 0, 0, 0, 64, 64).Should().NotBeNull();
        PlantPicture? tile = tiles.DrawTile("{ \"habit\": \"slender\" }", 64, 64);
        PlantPicture? again = open.DrawText("{ \"habit\": \"round\", \"seed\": 2 }", problems, 0.5f, 0, 0, 0, 64, 64);

        CountDrawn(tile).Should().BePositive();
        CountDrawn(again).Should().BePositive();
    }

    [Fact]
    public void APlantWhoseLeafPictureIsGoneIsStillDrawn()
    {
        PlantPreview preview = _builder.Build();

        PlantPicture? picture = preview.DrawTile("{ \"habit\": \"round\", \"leaves\": { \"texture\": \"Gone.png\" } }", 64, 64);

        CountDrawn(picture).Should().BePositive();
    }

    [Fact]
    public void APlantOfAnotherTextIsDrawnAfterOneThatCantBeRead()
    {
        PlantPreview preview = _builder.Build();
        PlantPicture first = preview.DrawTile(Round, 64, 64)!;

        Action broken = () => preview.DrawTile("{ \"habit\": ", 64, 64);
        broken.Should().Throw<System.Text.Json.JsonException>();
        PlantPicture again = preview.DrawTile(Round, 64, 64)!;

        CountDrawn(again).Should().Be(CountDrawn(first));
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    private static int CountDrawn(PlantPicture? picture)
    {
        int count = 0;
        for (int i = 3; i < picture!.Pixels.Length; i += 4)
        {
            if (picture.Pixels[i] != 0)
            {
                count++;
            }
        }

        return count;
    }
}
