using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Plays an arrangement as its bus's music or ambience, taking the place of the one there on its next bar, and passes the signal straight on.</summary>
public sealed class PlayMusicNode : FlowNode<FlowOutput>
{
    /// <summary>The <c>music</c> data asset.</summary>
    [ContentFile(".fvmusic", ".fvdata", DataType = "music")]
    public string Music { get; set; } = string.Empty;

    public override string Describe() => $"Play the music {Music}";

    protected override void Execute(FlowContext<FlowOutput> context)
    {
        IMusicPlayer? music = context.Conditions.GetService<IMusicPlayer>();
        music?.Play(Music);
        context.Trigger(FlowOutput.Out);
    }
}
