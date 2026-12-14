using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Runtime.Loop;
using FlickerVoid.EngineLegacy.Runtime.Saves;

using Microsoft.Extensions.Logging.Abstractions;

using StbImageSharp;

namespace FlickerVoid.EngineLegacy.Hosting.Tests;

/// <summary>
/// Builds the pictures of a game's saves, kept in a temporary folder, over a scene whose pictures the test hands over: frames of one
/// colour in Bgra8, their rows padded past their width.
/// </summary>
internal sealed class SavePicturesTestsBuilder : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
    private readonly Game _game = new(NullLoggerFactory.Instance);
    private readonly List<Action<ScenePicture>> _asked = [];
    private SavePictures? _pictures;

    public SaveSystem Saves { get; private set; } = null!;

    /// <summary>How many pictures are asked for and not handed over yet.</summary>
    public int Asked => _asked.Count;

    public SavePictures Build()
    {
        SaveSettings settings = new() { Folder = _folder };
        Saves = _game.AddSaves(settings);
        IScenePictures scene = Substitute.For<IScenePictures>();
        scene.When(source => source.TakePicture(Arg.Any<Action<ScenePicture>>()))
            .Do(call => _asked.Add(call.Arg<Action<ScenePicture>>()));
        _pictures = new SavePictures(Saves, scene, NullLogger<SavePictures>.Instance);
        return _pictures;
    }

    /// <summary>Hands a frame of the size and colour to whoever asked for a picture, and waits for the pictures to be written.</summary>
    public async Task FrameAsync(int width, int height, byte red, byte green, byte blue)
    {
        int pitch = (width * 4) + 64;
        byte[] pixels = new byte[pitch * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int at = (y * pitch) + (x * 4);
                pixels[at] = blue;
                pixels[at + 1] = green;
                pixels[at + 2] = red;
                pixels[at + 3] = 255;
            }
        }

        ScenePicture picture = new(width, height, pitch, PixelFormat.Bgra8UNormSrgb, pixels);
        Action<ScenePicture>[] asked = [.. _asked];
        _asked.Clear();
        foreach (Action<ScenePicture> taken in asked)
        {
            taken(picture);
        }

        await _pictures!.Pending;
    }

    /// <summary>The slot's picture as written, or null when it has none.</summary>
    public ImageResult? ReadPicture(string slot)
    {
        string path = Saves.GetPicturePath(slot)!;
        if (!File.Exists(path))
        {
            return null;
        }

        byte[] bytes = File.ReadAllBytes(path);
        return ImageResult.FromMemory(bytes, ColorComponents.RedGreenBlue);
    }

    public void Dispose()
    {
        _pictures?.Dispose();
        _game.Dispose();
        if (Directory.Exists(_folder))
        {
            Directory.Delete(_folder, recursive: true);
        }
    }
}
