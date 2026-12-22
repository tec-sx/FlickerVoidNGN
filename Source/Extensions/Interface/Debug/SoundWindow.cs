using System.Numerics;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What is heard: the voices playing, the sounds refused one, the emitters without one, the rays cast and where the ears are.</summary>
public sealed class SoundWindow : TextWindow
{
    private readonly AudioManager _audio;

    public SoundWindow(AudioManager audio)
        : base("Sound", "Framework")
    {
        _audio = audio;
    }

    protected override void Write(DebugText line)
    {
        AudioStatistics statistics = new AudioStatistics();
        _audio.GetStatistics(ref statistics);
        line.Add("Voices ").Add(statistics.Voices).Add(" of ").Add(SoundManager.MaxVoices).Add(", sounds ").Add(statistics.Sounds).Add(", refused ").Add(statistics.Refused).End();
        line.Add("Placed ").Add(statistics.Placed).Add(", dulled by walls ").Add(statistics.Occluded).Add(", rays ").Add(statistics.Rays).End();
        line.Add("Emitters ").Add(statistics.Emitters).Add(", without a voice ").Add(statistics.Quiet).End();
        line.Add("Started late ").Add(statistics.LateStarts).Add(", by at most ").Add(statistics.LatestStart * 1000.0 / AudioFormat.SampleRate, "0.0").Add(" ms").End();
        line.End();
        Vector3 ears = statistics.Ears;
        line.Add("Ears at ").Add(ears.X, "0.0").Add(", ").Add(ears.Y, "0.0").Add(", ").Add(ears.Z, "0.0");
        if (_audio.IsIndoors)
        {
            line.Add(", indoors");
        }

        line.End();
    }
}
