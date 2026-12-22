using System.Globalization;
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
        ImGui.TextUnformatted("Voices " + statistics.Voices + " of " + SoundManager.MaxVoices + ", sounds " + statistics.Sounds + ", refused " + statistics.Refused);
        ImGui.TextUnformatted("Placed " + statistics.Placed + ", dulled by walls " + statistics.Occluded + ", rays " + statistics.Rays);
        ImGui.TextUnformatted("Emitters " + statistics.Emitters + ", without a voice " + statistics.Quiet);
        ImGui.Separator();
        Vector3 ears = statistics.Ears;
        ImGui.TextUnformatted("Ears at " + ears.ToString("0.0", CultureInfo.InvariantCulture) + ", indoors " + _audio.IsIndoors);
    }
}
