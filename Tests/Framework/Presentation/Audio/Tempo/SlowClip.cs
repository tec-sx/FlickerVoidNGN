using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio.Tests;

namespace Straylight.Framework.Presentation.Audio.Tempo.Tests;

/// <summary>A clip of halves whose first step uses up the background's turn, so that the rest is made by whoever needs it, counted.</summary>
internal sealed class SlowClip : ClipFiller
{
    private const int Step = 1000;

    private readonly int _frames;
    private int _made;

    public SlowClip(int frames)
    {
        _frames = frames;
    }

    /// <summary>The frames made so far.</summary>
    public int Made => Volatile.Read(ref _made);

    public SoundClip Create(TestSound sound)
    {
        return sound.Sound.CreateClip(this, 1, _frames);
    }

    public override int Fill(Span<float> samples, int ready)
    {
        if (ready == 0)
        {
            Thread.Sleep(150);
        }

        samples.Slice(ready, Step).Fill(0.5f);
        Volatile.Write(ref _made, ready + Step);
        return Step;
    }

    public override void Dispose()
    {
    }
}
