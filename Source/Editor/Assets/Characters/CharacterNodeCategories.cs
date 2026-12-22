using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;

namespace Straylight.Editor.Assets.Characters;

/// <summary>The section of the character a setup's node reads its settings from: IK for limbs, look and feet, Jiggle for chains, Impulses for impulses.</summary>
public static class CharacterNodeCategories
{
    public static CharacterCategory? Find(GraphNode node)
    {
        if (node is LimbIkNode || node is LookNode || node is FeetNode || node is LocomotionStyleNode)
        {
            return CharacterCategory.Ik;
        }

        if (node is JiggleNode)
        {
            return CharacterCategory.Jiggle;
        }

        if (node is ImpulseNode)
        {
            return CharacterCategory.Impulses;
        }

        return null;
    }
}
