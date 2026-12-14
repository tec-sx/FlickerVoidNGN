using System.Numerics;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Rendering;
using FlickerVoid.EngineLegacy.Rendering.Pipeline;

using Hexa.NET.ImGui;

namespace FlickerVoid.EngineLegacy.Debug;

/// <summary>
/// Where animation's time goes and what it poses: the animation system's time a frame, phase by phase, averaged over about a
/// second; the characters it gathered, worked out anew and held; how many the renderer drew from posed buffers of their own and
/// as instanced skins, and at which levels of detail; and the bytes of skins uploaded a frame.
/// </summary>
public sealed class AnimationWindow : DebugWindow
{
    /// <summary>The budget of a frame at 60 frames per second.</summary>
    private const double FrameMilliseconds = 1000.0 / 60;

    private readonly AnimationSystem _animation;
    private readonly SceneRenderer _renderer;

    public AnimationWindow(AnimationSystem animation, SceneRenderer renderer)
        : base("Animation", "Engine")
    {
        _animation = animation;
        _renderer = renderer;
    }

    public override Vector2 DefaultSize => new(440, 360);

    public override void Render()
    {
        AnimationStatistics statistics = _animation.Statistics;
        double share = statistics.Total / FrameMilliseconds * 100;
        ImGui.SeparatorText("Time a frame");
        ImGui.Text($"{statistics.Total:0.00} ms, {share:0.0}%% of a frame at 60 fps");
        RenderPhase("Gather", statistics.Gathering, statistics.Total);
        RenderPhase("Update", statistics.Updating, statistics.Total);
        RenderPhase("Skin", statistics.Skinning, statistics.Total);
        RenderPhase("Finish", statistics.Finishing, statistics.Total);

        ImGui.SeparatorText("Characters");
        int takes = statistics.Characters - statistics.Animators;
        ImGui.Text($"{statistics.Characters} posed: {statistics.Changed} anew, {statistics.Held} held");
        ImGui.Text($"{statistics.Animators} through a setup, {takes} playing their mesh's takes");

        RenderStatistics drawn = _renderer.Statistics;
        IReadOnlyList<int> levels = drawn.PosedLevels;
        ImGui.SeparatorText("Drawn");
        ImGui.Text($"Own posed buffers {drawn.Posed}, {drawn.Skinned} of them skinned this frame");
        ImGui.Text($"Instanced skins {drawn.InstancedSkins}");
        ImGui.Text($"Levels of detail 0/1/2/3+: {levels[0]} / {levels[1]} / {levels[2]} / {levels[3]}");

        ImGui.SeparatorText("Memory");
        int bytes = _animation.Palette.Bytes;
        ImGui.Text($"Skins uploaded a frame: {DebugFormat.Bytes(bytes)}");
    }

    private static void RenderPhase(string name, double milliseconds, double total)
    {
        float part = 0;
        if (total > 0)
        {
            part = (float)(milliseconds / total);
        }

        string label = $"{name} {milliseconds:0.000} ms";
        Vector2 size = new(-1, 0);
        ImGui.ProgressBar(part, size, label);
    }
}
