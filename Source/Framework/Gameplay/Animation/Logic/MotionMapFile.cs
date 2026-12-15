using System.Collections.Generic;
using System.Text.Json;

namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>
/// A motion map (<c>.slmotions</c>): how one character, or a held item, does the motions setups name: each motion's entries, by
/// tags, and the transitions between motions. Maps stack, the top first, and the game pushes and pops them while playing.
/// </summary>
public sealed class MotionMapFile : IAnimationData
{
    public const string Extension = ".slmotions";

    public Dictionary<string, List<MotionEntry>> Motions = new Dictionary<string, List<MotionEntry>>();

    public List<MotionTransition> Transitions = new List<MotionTransition>();

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Motions = reader.ReadObjectListMap(data, "motions", Motions);
        Transitions = reader.ReadObjects(data, "transitions", Transitions);
    }
}
