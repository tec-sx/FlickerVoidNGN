using Straylight.Editor.Assets.Music;

namespace Straylight.Editor.Assets.Tests.Music;

public sealed class MusicDocumentTests : IDisposable
{
    private const string Path = "Music/Yard.slmusic";

    private readonly UnsavedContentTestsBuilder _files = new UnsavedContentTestsBuilder();

    public void Dispose()
    {
        _files.Dispose();
    }

    [Fact]
    public void PutsOnlyWhatIsEditedInTheFile()
    {
        const string file = """
            {
              "tempo": 90, // slow
              "layers": [
                // Never stops.
                { "name": "Wind", "clips": [ { "sound": "Sounds/Yard.ogg", "bar": 1, "bars": 24 } ], "fadeIn": 2 },
                { "name": "Birds", "clips": [ { "sound": "Sounds/Chirp.ogg", "bar": 7, "bars": 15 } ] }
              ]
            }
            """;
        UnsavedContent content = _files.WithFile(Path, file).Build();
        MusicDocument document = new MusicDocument(content, Path);

        document.Arrangement.Layers[1].Gain = 0.5f;
        document.Arrangement.Layers[0].Clips[0].Bars = 16;
        document.Hold();
        content.Save(Path);

        _files.ReadFile(Path).Should().Be(file.Replace("24", "16").Replace("15 } ] }", "15 } ], \"gain\": 0.5 }"));
    }
}
