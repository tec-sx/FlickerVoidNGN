using Straylight.Extensions.Character;
using Straylight.Framework;

namespace Straylight.Kits.Creatures;

/// <summary>
/// The bodies a game's characters start from, as a kit a game lists after the Character extension, which moves them: skeletons and
/// boxy characters of three kinds, one folder each. The content build puts them under <c>Kits/Creatures</c> for any program that
/// references the kit. It runs no code of its own yet. Pattern: Plugin.
/// </summary>
public sealed class CreaturesKit : GameModule
{
    /// <summary>Where the content build puts the bodies on two legs.</summary>
    public const string Biped = "Kits/Creatures/Biped/";

    /// <summary>The UE5 Mannequin's skeleton, its 93 joint names and parenting in a pose of our own.</summary>
    public const string HumanoidSkeleton = Biped + "Humanoid.slskeleton";

    /// <summary>Mixamo's standard skeleton, for Mixamo's characters and clips.</summary>
    public const string MixamoSkeleton = Biped + "Mixamo.slskeleton";

    /// <summary>The boxy person: a character file with arms, legs, feet and a look, and no setup.</summary>
    public const string Person = Biped + "Person.slcharacter";

    /// <summary>Where the content build puts the bodies on four legs.</summary>
    public const string Quadruped = "Kits/Creatures/Quadruped/";

    /// <summary>The four-legged skeleton: a spine, a neck and head, hind legs, forelegs and a tail.</summary>
    public const string QuadrupedSkeleton = Quadruped + "Quadruped.slskeleton";

    /// <summary>The boxy dog: a character file with legs, forelegs, four feet, a look and a swinging tail, and no setup.</summary>
    public const string Dog = Quadruped + "Dog.slcharacter";

    /// <summary>Where the content build puts the bodies with wings.</summary>
    public const string Volant = "Kits/Creatures/Volant/";

    /// <summary>The flying skeleton: a spine, a neck and head, wings, legs, forelegs for four-legged fliers and a tail.</summary>
    public const string VolantSkeleton = Volant + "Volant.slskeleton";

    /// <summary>The boxy bird: a character file with legs, wings, two feet and a look, and no setup.</summary>
    public const string Bird = Volant + "Bird.slcharacter";

    public override string Name
    {
        get
        {
            return "Creatures";
        }
    }

    /// <summary>Refuses a game that does not list the Character extension before it.</summary>
    public override void Load(Game game)
    {
        CharacterExtension.Require(game, Name);
    }
}
