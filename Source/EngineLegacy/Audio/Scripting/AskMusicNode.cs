using FlickerVoid.EngineLegacy.Audio.Music;
using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Audio.Scripting;

/// <summary>Asks the music for a tag, or lets go of it, and passes the signal straight on.</summary>
public sealed class AskMusicNode : FlowNode<FlowOutput>
{
    public Tag Tag { get; set; }

    /// <summary>Whether it lets go of the tag instead of asking for it.</summary>
    public bool Release { get; set; }

    public override string Describe() => Release ? $"Release the music's {Tag.Name}" : $"Ask the music for {Tag.Name}";

    protected override void Execute(FlowContext<FlowOutput> context)
    {
        IMusicPlayer? music = context.Conditions.GetService<IMusicPlayer>();
        if (Release)
        {
            music?.Release(Tag);
        }
        else
        {
            music?.Ask(Tag);
        }

        context.Trigger(FlowOutput.Out);
    }
}
