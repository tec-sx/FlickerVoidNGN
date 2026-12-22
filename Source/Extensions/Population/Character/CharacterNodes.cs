using Straylight.Extensions.Character.Feet;
using Straylight.Extensions.Character.Styles;
using Straylight.Extensions.Character.Warps;
using Straylight.Framework.Animation.Graphs;

namespace Straylight.Extensions.Character;

/// <summary>Makes the Character extension's pose graph nodes for the animation's kinds, each reading what the one trait found and keeps.</summary>
internal sealed class CharacterNodes
{
    private readonly CharacterTrait _trait;

    public CharacterNodes(CharacterTrait trait)
    {
        _trait = trait;
    }

    public GraphNode CreateFeet()
    {
        return new FeetNode(_trait);
    }

    public GraphNode CreateLean()
    {
        return new LeanNode(_trait);
    }

    public GraphNode CreateLocomotionStyle()
    {
        return new LocomotionStyleNode(_trait);
    }

    public GraphNode CreateStrideWarp()
    {
        return new StrideWarpNode(_trait);
    }

    public GraphNode CreateOrientationWarp()
    {
        return new OrientationWarpNode(_trait);
    }

    public GraphNode CreateSteeringWarp()
    {
        return new SteeringWarpNode(_trait);
    }

    public GraphNode CreateSlopeWarp()
    {
        return new SlopeWarpNode(_trait);
    }
}
