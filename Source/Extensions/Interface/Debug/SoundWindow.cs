using System.Numerics;
using Hexa.NET.ImGui;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What is heard: the voices playing, the sounds refused one, the emitters without one, the rays cast and where the ears are.</summary>
public sealed class SoundWindow : DebugWindow
{
    private readonly AudioManager _audio;

    public SoundWindow(AudioManager audio)
        : base("Sound", "Framework")
    {
        _audio = audio;
    }

    public override void Draw()
    {
        AudioStatistics statistics = new AudioStatistics();
        _audio.GetStatistics(ref statistics);
        DebugText line = DebugText.Line;
        line.Add("Voices ").Add(statistics.Voices).Add(" of ").Add(SoundManager.MaxVoices).Add(", sounds ").Add(statistics.Sounds).Add(", refused ").Add(statistics.Refused).Draw();
        line.Add("Placed ").Add(statistics.Placed).Add(", dulled by walls ").Add(statistics.Occluded).Add(", rays ").Add(statistics.Rays).Draw();
        line.Add("Emitters ").Add(statistics.Emitters).Add(", without a voice ").Add(statistics.Quiet).Draw();
        line.Add("Started late ").Add(statistics.LateStarts).Add(", by at most ").Add(statistics.LatestStart * 1000.0 / AudioFormat.SampleRate, "0.0").Add(" ms").Draw();
        ImGui.Separator();
        Vector3 ears = statistics.Ears;
        line.Add("Ears at ").Add(ears.X, "0.0").Add(", ").Add(ears.Y, "0.0").Add(", ").Add(ears.Z, "0.0");
        if (_audio.IsIndoors)
        {
            line.Add(", indoors");
        }

        line.Draw();
    }
}
