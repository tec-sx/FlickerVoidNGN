using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// What characters' logic reads beyond the character: the entities, facts and tags the rules' conditions read, the binding
/// sources and the player of the timelines its motion entries play.
/// </summary>
internal sealed class LogicSources
{
    public readonly EntityManager Entities;

    public readonly FactDatabase Facts;

    public readonly TagTable Tags;

    public readonly AnimationBindings Bindings;

    public readonly TimelinePlayer? Timelines;

    public LogicSources(EntityManager entities, FactDatabase facts, TagTable tags, AnimationBindings bindings, TimelinePlayer? timelines)
    {
        Entities = entities;
        Facts = facts;
        Tags = tags;
        Bindings = bindings;
        Timelines = timelines;
    }
}
