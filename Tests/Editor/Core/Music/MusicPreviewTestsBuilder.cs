using System;

using Straylight.Editor.Core.Music;
using Straylight.Editor.Music.Files;

namespace Straylight.Editor.Core.Tests.Music;

/// <summary>Builds the preview over a Content folder of one-bar loops at 240 BPM (a bar a second), with no sound device, and runs it on.</summary>
internal sealed class MusicPreviewTestsBuilder : IDisposable
{
    private readonly MusicTestContent _content = new MusicTestContent();

    public MusicPreviewTestsBuilder()
    {
        _content.WithWav("Loop.wav", 1);
    }

    public MusicArrangement Arrangement { get; } = new MusicArrangement { Tempo = 240 };

    public MusicPreviewTestsBuilder WithLayer(string name, params string[] triggers)
    {
        MusicLayer layer = new MusicLayer { Name = name };
        layer.Clips.Add(new MusicClip { Sound = "Loop.wav", Bar = 1, Bars = 4 });
        foreach (string trigger in triggers)
        {
            layer.Triggers.Add(new Tag(trigger));
        }

        Arrangement.Layers.Add(layer);
        return this;
    }

    public MusicPreview Build()
    {
        return _content.Preview();
    }

    public static void Run(MusicPreview preview, int frames)
    {
        for (int frame = 0; frame < frames; frame++)
        {
            preview.Tick(TimeSpan.FromMilliseconds(16));
        }
    }

    public void Dispose()
    {
        _content.Dispose();
    }
}
