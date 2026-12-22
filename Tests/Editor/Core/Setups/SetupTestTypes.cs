using Straylight.Editor.Core.Setups.Files;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Extensions.Gameplay.Character.Styles;
using Straylight.Extensions.Gameplay.Character.Warps;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Tests.Setups;

/// <summary>The kinds a game on the Character extension reads its setups with: the Framework's own, the extension's nodes and its stance.</summary>
internal sealed class SetupTestTypes
{
    public static readonly CharacterTrait Trait = new CharacterTrait(null);

    public static SetupTypes Create()
    {
        return Create(null);
    }

    /// <summary>The kinds with the game's rules, which read the rule conditions and effects a setup names.</summary>
    public static SetupTypes Create(RuleTypes? rules)
    {
        AnimationTypes kinds = new AnimationTypes();
        SetupTestTypes nodes = new SetupTestTypes();
        kinds.RegisterNode("feet", nodes.CreateFeet);
        kinds.RegisterNode("lean", nodes.CreateLean);
        kinds.RegisterNode("locomotionStyle", nodes.CreateLocomotionStyle);
        kinds.RegisterNode("strideWarp", nodes.CreateStrideWarp);
        kinds.RegisterNode("orientationWarp", nodes.CreateOrientationWarp);
        kinds.RegisterNode("slopeWarp", nodes.CreateSlopeWarp);
        kinds.RegisterNode("steeringWarp", nodes.CreateSteeringWarp);
        kinds.RegisterTimelineBlock(TimelineStance.Name, TimelineStance.Create);
        return new SetupTypes(kinds, SetupTags.Registry, rules);
    }

    private GraphNode CreateFeet()
    {
        return new FeetNode(Trait);
    }

    private GraphNode CreateLean()
    {
        return new LeanNode(Trait);
    }

    private GraphNode CreateLocomotionStyle()
    {
        return new LocomotionStyleNode(Trait);
    }

    private GraphNode CreateStrideWarp()
    {
        return new StrideWarpNode(Trait);
    }

    private GraphNode CreateOrientationWarp()
    {
        return new OrientationWarpNode(Trait);
    }

    private GraphNode CreateSteeringWarp()
    {
        return new SteeringWarpNode(Trait);
    }

    private GraphNode CreateSlopeWarp()
    {
        return new SlopeWarpNode(Trait);
    }
}
