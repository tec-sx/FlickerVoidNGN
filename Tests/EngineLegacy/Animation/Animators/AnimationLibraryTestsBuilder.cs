using FlickerVoid.EngineLegacy.Animation.Animators;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Tests.Clips;
using FlickerVoid.EngineLegacy.Runtime.Content;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Animation.Tests.Animators;

/// <summary>Builds an <see cref="AnimationLibrary"/> over a content folder of its own.</summary>
internal sealed class AnimationLibraryTestsBuilder : IDisposable
{
    private readonly string _folder;

    public AnimationLibraryTestsBuilder()
    {
        string name = Path.GetRandomFileName();
        _folder = Path.Combine(Path.GetTempPath(), name);
        Directory.CreateDirectory(_folder);
        Content = new ContentManager(_folder);
    }

    public ContentManager Content { get; }

    /// <summary>A built clip of the small test body at the path.</summary>
    public AnimationLibraryTestsBuilder WithClip(string path)
    {
        Clip clip = new ClipCompressorTestsBuilder().Build();
        string fullPath = Path.Combine(_folder, path + AnimationLibrary.BuiltClipSuffix);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        using FileStream stream = File.Create(fullPath);
        ClipBinary.Write(clip, stream);
        return this;
    }

    public AnimationLibrary Build() => new(Content, null, NullLogger.Instance);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }
}
