using FlickerVoid.EngineLegacy.Graphics.Textures;
using FlickerVoid.EngineLegacy.Runtime.Saves;

using Microsoft.Extensions.Logging;

using StbImageWriteSharp;

namespace FlickerVoid.EngineLegacy.Hosting;

/// <summary>
/// Keeps a picture of the scene beside each save (<see cref="SaveSystem.GetPicturePath"/>): once a save is written it asks for a
/// picture of the next frame, shrinks it to fit <see cref="Width"/> by <see cref="Height"/> and writes it as a JPEG on a worker,
/// so the frame doesn't wait.
/// </summary>
public sealed partial class SavePictures : IDisposable
{
    public const int Width = 640;
    public const int Height = 360;

    private const int Quality = 85;
    private static readonly TimeSpan LongestWait = TimeSpan.FromSeconds(5);

    private readonly SaveSystem _saves;
    private readonly IScenePictures _scene;
    private readonly ILogger<SavePictures> _logger;
    private readonly Lock _writing = new();

    public SavePictures(SaveSystem saves, IScenePictures scene, ILogger<SavePictures> logger)
    {
        _saves = saves;
        _scene = scene;
        _logger = logger;
        saves.Saved += HandleSaved;
    }

    /// <summary>The pictures still being written, one after another; done when none are.</summary>
    public Task Pending { get; private set; } = Task.CompletedTask;

    /// <summary>Stops taking pictures and waits a little for those being written, so a save made as the game quits keeps its picture.</summary>
    public void Dispose()
    {
        _saves.Saved -= HandleSaved;
        Task pending;
        lock (_writing)
        {
            pending = Pending;
        }

        pending.Wait(LongestWait);
    }

    /// <summary>The size of a picture of a frame: as large as fits the bounds with the frame's shape, never larger than the frame.</summary>
    internal static (int Width, int Height) Fit(int width, int height)
    {
        double widthScale = (double)Width / width;
        double heightScale = (double)Height / height;
        double fitScale = Math.Min(widthScale, heightScale);
        double scale = Math.Min(1, fitScale);
        int fittedWidth = (int)Math.Round(width * scale);
        int fittedHeight = (int)Math.Round(height * scale);
        return (Math.Max(1, fittedWidth), Math.Max(1, fittedHeight));
    }

    /// <summary>Averages the picture's pixels into a smaller one, as rows of red, green and blue bytes.</summary>
    internal static byte[] Shrink(ScenePicture picture, int width, int height, bool blueFirst)
    {
        byte[] shrunk = new byte[width * height * 3];
        int red = blueFirst ? 2 : 0;
        int blue = blueFirst ? 0 : 2;
        for (int y = 0; y < height; y++)
        {
            int top = y * picture.Height / height;
            int bottom = Math.Max(top + 1, (y + 1) * picture.Height / height);
            for (int x = 0; x < width; x++)
            {
                int left = x * picture.Width / width;
                int right = Math.Max(left + 1, (x + 1) * picture.Width / width);
                int sumRed = 0;
                int sumGreen = 0;
                int sumBlue = 0;
                for (int row = top; row < bottom; row++)
                {
                    int at = (row * picture.RowPitch) + (left * 4);
                    for (int column = left; column < right; column++)
                    {
                        sumRed += picture.Pixels[at + red];
                        sumGreen += picture.Pixels[at + 1];
                        sumBlue += picture.Pixels[at + blue];
                        at += 4;
                    }
                }

                int count = (bottom - top) * (right - left);
                int to = ((y * width) + x) * 3;
                shrunk[to] = (byte)(sumRed / count);
                shrunk[to + 1] = (byte)(sumGreen / count);
                shrunk[to + 2] = (byte)(sumBlue / count);
            }
        }

        return shrunk;
    }

    private void HandleSaved(SaveMetadata metadata)
    {
        string? path = _saves.GetPicturePath(metadata.Slot);
        if (path is not null)
        {
            _scene.TakePicture(picture => Queue(picture, path));
        }
    }

    private void Queue(ScenePicture picture, string path)
    {
        lock (_writing)
        {
            Pending = Pending.ContinueWith(_ => Write(picture, path), CancellationToken.None, TaskContinuationOptions.None, TaskScheduler.Default);
        }
    }

    /// <summary>Writes the picture beside its save through a temporary file, so a picture is never read half written.</summary>
    private void Write(ScenePicture picture, string path)
    {
        bool blueFirst = picture.Format is PixelFormat.Bgra8UNorm or PixelFormat.Bgra8UNormSrgb;
        bool redFirst = picture.Format is PixelFormat.Rgba8UNorm or PixelFormat.Rgba8UNormSrgb;
        if (!blueFirst && !redFirst)
        {
            LogUnknownFormat(path, picture.Format);
            return;
        }

        (int width, int height) = Fit(picture.Width, picture.Height);
        byte[] pixels = Shrink(picture, width, height, blueFirst);
        string temporary = path + ".tmp";
        try
        {
            using (FileStream stream = File.Create(temporary))
            {
                ImageWriter writer = new();
                writer.WriteJpg(pixels, width, height, ColorComponents.RedGreenBlue, stream, Quality);
            }

            File.Move(temporary, path, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            LogUnwritten(path, exception.Message);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The save picture {Path} can't be written: {Reason}")]
    private partial void LogUnwritten(string path, string reason);

    [LoggerMessage(Level = LogLevel.Warning, Message = "The save picture {Path} isn't written: frames in {Format} can't be read.")]
    private partial void LogUnknownFormat(string path, PixelFormat format);
}
