using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Flow.Graphs;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Triggers a shot layer of the music heard by its name, queuing its next block in the cue heard, and passes the signal straight on.</summary>
public sealed class PlayMusicShotNode : FlowNode<FlowOutput>
{
    public string Shot { get; set; } = string.Empty;

    public override string Describe() => $"Play the music shot {Shot}";

    protected override void Execute(FlowContext<FlowOutput> context)
    {
        IMusicPlayer? music = context.Conditions.GetService<IMusicPlayer>();
        music?.PlayShot(Shot);
        context.Trigger(FlowOutput.Out);
    }
}
