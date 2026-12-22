using Straylight.Extensions.Character.Feet;
using Straylight.Extensions.Character.Styles;
using Straylight.Framework.Animation;
using Straylight.Framework.Animation.Graphs;
using Straylight.Framework.Animation.Tests.Procedural;

namespace Straylight.Extensions.Character.Tests;

/// <summary>
/// Builds the Animation tests' procedural node body (<see cref="ProceduralNodeTestsBuilder"/>) as a character: its legs its feet
/// (and its forelegs, when asked), walking in a style when given one, through one trait every node test shares, registered once.
/// </summary>
internal static class CharacterNodeTestsBuilder
{
    /// <summary>The trait the nodes under test read; it finds no ground itself, so a test sets the ground in <see cref="Feet"/>.</summary>
    public static readonly CharacterTrait Trait = Register();

    public static ProceduralNodeTestsBuilder Create(bool forelegs = false, LocomotionStyle? style = null, float floor = 0)
    {
        CharacterBlocks blocks = new() { Feet = new CharacterFeet { Left = "Leg.Left", Right = "Leg.Right", Floor = floor } };
        if (forelegs)
        {
            blocks.Feet.FrontLeft = "Foreleg.Left";
            blocks.Feet.FrontRight = "Foreleg.Right";
        }

        if (style is not null)
        {
            blocks.Style = new StyleChoice { Values = style };
        }

        return new ProceduralNodeTestsBuilder().WithTrait(Trait, blocks);
    }

    /// <summary>Where the instance's feet stand, which a test sets the ground of and reads the feet from.</summary>
    public static FeetState Feet(PoseGraphInstance instance) => Trait.FindFeet(instance.Inputs)!;

    private static CharacterTrait Register()
    {
        CharacterTrait trait = new(null);
        new AnimationTypes().RegisterTrait(trait);
        return trait;
    }
}
