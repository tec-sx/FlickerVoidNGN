using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Quadruped;

/// <summary>
/// Four-legged animals, as a Framework extension a game lists after the Character extension, which it builds on. It brings
/// content: the four-legged skeleton and the dog, a boxy character to start from on it, which the content build puts under
/// <c>Extensions/Quadruped</c> for any program that references the extension. It runs no code of its own yet. Pattern: Plugin.
/// </summary>
public sealed class QuadrupedExtension : GameModule
{
    /// <summary>Where the content build puts the extension's content.</summary>
    public const string Folder = "Extensions/Quadruped/";

    /// <summary>The four-legged skeleton: a spine, a neck and head, hind legs, forelegs and a tail.</summary>
    public const string Skeleton = Folder + "Quadruped.slskeleton";

    /// <summary>The boxy dog: a character file with legs, forelegs, four feet, a look and a swinging tail, and no setup.</summary>
    public const string Dog = Folder + "Dog.slcharacter";

    public override string Name
    {
        get
        {
            return "Quadruped";
        }
    }

    /// <summary>Refuses a game that does not list the Character extension before it.</summary>
    public override void Load(Game game)
    {
        CharacterExtension.Require(game, Name);
    }
}
