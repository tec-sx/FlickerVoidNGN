using System.Numerics;

using FlickerVoid.EngineLegacy.Debug;

using Hexa.NET.ImGui;

namespace FlickerVoid.Samples.CrowdLegacy;

/// <summary>The crowd sample's panel: how many foxes walk, how many of them are posed in full, and how fast they walk.</summary>
public sealed class CrowdWindow : DebugWindow
{
    private const int MaxCount = 4_000;
    private const int MaxFull = 200;

    private readonly CrowdSystem _crowd;

    public CrowdWindow(CrowdSystem crowd)
        : base("Crowd", "Crowd")
    {
        _crowd = crowd;
    }

    public override Vector2 DefaultSize => new(440, 100);

    public override void Render()
    {
        int count = _crowd.Count;
        if (ImGui.SliderInt("Characters", ref count, 0, MaxCount))
        {
            _crowd.Count = count;
        }

        int full = _crowd.Full;
        if (ImGui.SliderInt("Posed in full", ref full, 0, MaxFull))
        {
            _crowd.Full = full;
        }

        float speed = _crowd.Speed;
        if (ImGui.SliderFloat("Walking speed", ref speed, 0, 2))
        {
            _crowd.Speed = speed;
        }
    }
}
