using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework;

namespace Straylight.Extensions.Gameplay.Volant;

/// <summary>
/// Fliers, as a Framework extension a game lists after the Character extension, which it builds on. It brings content: the
/// flying skeleton and the bird, a boxy character on two legs to start from on it, which the content build puts under
/// <c>Extensions/Volant</c> for any program that references the extension. It runs no code of its own yet. Pattern: Plugin.
/// </summary>
public sealed class VolantExtension : GameModule
{
    /// <summary>Where the content build puts the extension's content.</summary>
    public const string Folder = "Extensions/Volant/";

    /// <summary>The flying skeleton: a spine, a neck and head, wings, legs, forelegs for four-legged fliers and a tail.</summary>
    public const string Skeleton = Folder + "Volant.slskeleton";

    /// <summary>The boxy bird: a character file with legs, wings, two feet and a look, and no setup.</summary>
    public const string Bird = Folder + "Bird.slcharacter";

    public override string Name
    {
        get
        {
            return "Volant";
        }
    }

    /// <summary>Refuses a game that does not list the Character extension before it.</summary>
    public override void Load(Game game)
    {
        CharacterExtension.Require(game, Name);
    }
}
