namespace Straylight.Editor.Core.Music;

/// <summary>A sound file's length in seconds and its loudness at <see cref="ClipCatalog.PeakCount"/> places along it, from 0 to 1.</summary>
public sealed record ClipInfo(double Seconds, float[] Peaks);

/// <summary>Reads sound files once for the music editor, through <paramref name="load"/>, and keeps what it draws and measures from them.</summary>
public sealed class ClipCatalog(Func<string, ClipInfo?> load)
{
    public const int PeakCount = 512;

    private readonly Dictionary<string, ClipInfo?> _known = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The file's info; null for a file that is empty, missing or can't be read.</summary>
    public ClipInfo? Find(string file)
    {
        if (string.IsNullOrEmpty(file))
        {
            return null;
        }

        if (_known.TryGetValue(file, out ClipInfo? known))
        {
            return known;
        }

        ClipInfo? info = load(file);
        _known[file] = info;
        return info;
    }

    public void Forget() => _known.Clear();

    /// <summary>The length and the peaks of a sound's interleaved samples.</summary>
    public static ClipInfo Measure(ReadOnlySpan<float> samples, int channels, int sampleRate)
    {
        float[] peaks = new float[PeakCount];
        int frames = samples.Length / channels;
        for (int place = 0; place < PeakCount; place++)
        {
            int from = (int)((long)frames * place / PeakCount);
            int to = (int)((long)frames * (place + 1) / PeakCount);
            float loudest = 0;
            for (int frame = from; frame < to; frame++)
            {
                for (int channel = 0; channel < channels; channel++)
                {
                    float sample = MathF.Abs(samples[(frame * channels) + channel]);
                    loudest = MathF.Max(loudest, sample);
                }
            }

            peaks[place] = MathF.Min(1, loudest);
        }

        return new ClipInfo(frames / (double)sampleRate, peaks);
    }
}
