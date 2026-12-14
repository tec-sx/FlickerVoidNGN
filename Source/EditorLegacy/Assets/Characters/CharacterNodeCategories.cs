using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The section of the character a setup's node reads its settings from: IK for limbs, look and feet, Jiggle for chains, Impulses for impulses.</summary>
public static class CharacterNodeCategories
{
    public static CharacterCategory? Find(GraphNode node) => node switch
    {
        LimbIkNode or LookNode or FeetNode or LocomotionStyleNode => CharacterCategory.Ik,
        JiggleNode => CharacterCategory.Jiggle,
        ImpulseNode => CharacterCategory.Impulses,
        _ => null,
    };
}
