using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Biped;

/// <summary>
/// People, as a Framework extension a game lists after the Character extension, which it builds on. It brings content: the two
/// humanoid skeletons (the UE5 Mannequin's, <c>Humanoid</c>, and Mixamo's) and the person, a boxy character to start from on the
/// first, which the content build puts under <c>Extensions/Biped</c> for any program that references the extension. It runs no
/// code of its own yet. Pattern: Plugin.
/// </summary>
public sealed class BipedExtension : GameModule
{
    /// <summary>Where the content build puts the extension's content.</summary>
    public const string Folder = "Extensions/Biped/";

    /// <summary>The UE5 Mannequin's skeleton, its 93 joint names and parenting in a pose of our own.</summary>
    public const string Skeleton = Folder + "Humanoid.slskeleton";

    /// <summary>Mixamo's standard skeleton, for Mixamo's characters and clips.</summary>
    public const string Mixamo = Folder + "Mixamo.slskeleton";

    /// <summary>The boxy person: a character file with arms, legs, feet and a look, and no setup.</summary>
    public const string Person = Folder + "Person.slcharacter";

    public override string Name
    {
        get
        {
            return "Biped";
        }
    }

    /// <summary>Refuses a game that does not list the Character extension before it.</summary>
    public override void Load(Game game)
    {
        CharacterExtension.Require(game, Name);
    }
}
