using System;
using System.IO;
using Straylight.Extensions.Gameplay.Character.Feet;
using Straylight.Extensions.Gameplay.Character.Stances;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Physics;

namespace Straylight.Extensions.Gameplay.Character;

/// <summary>
/// Characters, as a Framework extension a game lists among its modules: what an animated thing needs to walk and stand. It adds to
/// the animation the trait <c>character</c> (a character file's <c>feet</c> and <c>style</c>, the ground found under the feet), the
/// pose graph nodes <c>feet</c>, <c>lean</c>, <c>locomotionStyle</c>, <c>strideWarp</c>, <c>orientationWarp</c>, <c>steeringWarp</c>
/// and <c>slopeWarp</c>, the timeline block <c>stance</c> with its places <c>Stand</c> and a fitted <c>Reach</c>, and the blend
/// spaces' phases <c>Footsteps</c>. List it before anything that reads animation files. Pattern: Plugin.
/// </summary>
public sealed class CharacterExtension : GameModule
{
    private CharacterTrait? _trait;
    private StanceFinder? _stances;
    private AnimationManager? _animation;
    private ViewpointSystem? _viewpoint;

    public override string Name
    {
        get
        {
            return "Character";
        }
    }

    /// <summary>The trait every animated thing has; null before the extension is loaded.</summary>
    public CharacterTrait? Trait
    {
        get
        {
            return _trait;
        }
    }

    /// <summary>Where characters stand to play timelines with a stance; null before the extension is loaded.</summary>
    public StanceFinder? Stances
    {
        get
        {
            return _stances;
        }
    }

    /// <summary>
    /// The game's Character extension, for an extension named <paramref name="by"/> that builds on it as it loads; throws when the
    /// game does not list Character before it.
    /// </summary>
    public static CharacterExtension Require(Game game, string by)
    {
        CharacterExtension? character;
        if (!game.Modules.TryGet(out character) || character is null || character.Trait is null)
        {
            throw new InvalidOperationException("The " + by + " extension builds on the Character extension: list Character before " + by + ".");
        }

        return character;
    }

    public override void Load(Game game)
    {
        Load(game.Animation, game.Physics, game.Transforms, game.Entities);
        ComponentKind? animator = game.Components.Find("animator");
        if (animator is not null)
        {
            animator.SetFiles("actor", new string[] { ".slactor", CharacterTrait.Extension });
        }

        if (game.Direction is not null && _trait is not null)
        {
            _viewpoint = new ViewpointSystem(_trait, game);
            game.Frame.Add(FramePhaseType.Logic, _viewpoint);
        }
    }

    /// <summary>Adds the extension's kinds and its finder to <paramref name="animation"/>, its ground found in <paramref name="physics"/>; with none, the ground is left as set.</summary>
    internal void Load(AnimationManager animation, PhysicsManager? physics, TransformManager transforms, EntityManager entities)
    {
        AnimationTypes types = animation.Types;
        _trait = new CharacterTrait(physics);
        types.RegisterTrait(_trait);
        CharacterNodes nodes = new CharacterNodes(_trait);
        types.RegisterNode("feet", nodes.CreateFeet);
        types.RegisterNode("lean", nodes.CreateLean);
        types.RegisterNode("locomotionStyle", nodes.CreateLocomotionStyle);
        types.RegisterNode("strideWarp", nodes.CreateStrideWarp);
        types.RegisterNode("orientationWarp", nodes.CreateOrientationWarp);
        types.RegisterNode("slopeWarp", nodes.CreateSlopeWarp);
        types.RegisterNode("steeringWarp", nodes.CreateSteeringWarp);
        types.RegisterTimelineBlock(TimelineStance.Name, TimelineStance.Create);
        types.RegisterPhases(BlendSpaceFile.Footsteps, new FootstepPhases());
        _stances = new StanceFinder(animation, transforms, entities);
        animation.Timelines.AddFinder(_stances);
        _animation = animation;
    }

    public override bool Check(Game game, string path)
    {
        if (Path.GetExtension(path) != CharacterTrait.Extension)
        {
            return false;
        }

        game.Animation.Library.FindActor(path);
        return true;
    }

    /// <summary>The timelines stop asking where characters stand; the kinds stay with the animation, which is left with the game.</summary>
    public override void Unload(Game game)
    {
        if (_viewpoint is not null)
        {
            game.Frame.Remove(_viewpoint);
            _viewpoint = null;
        }

        Unload();
    }

    internal void Unload()
    {
        if (_animation is not null && _stances is not null)
        {
            _animation.Timelines.RemoveFinder(_stances);
        }
    }
}
