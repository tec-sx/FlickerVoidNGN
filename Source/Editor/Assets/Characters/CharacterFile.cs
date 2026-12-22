using System.Collections.Generic;
using Straylight.Extensions.Gameplay.Character.Styles;

using Straylight.Editor.Assets.Characters.Prototypes;
using Straylight.Extensions.Gameplay.Character;
using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// A character file (<c>.slcharacter</c>) laid over what it extends, as the Character Tool shows it: the Framework's actor file,
/// the Character extension's feet and style, and the prototype settings it was generated from.
/// </summary>
public sealed class CharacterFile
{
    public const string Extension = ".slcharacter";

    public string Extends = "";

    public CharacterPrototype? Prototype;

    public string Skeleton = "";

    public string Setup = "";

    public List<string> Motions = new List<string>();

    public StyleChoice? Style;

    public Dictionary<string, ActorPart> Parts = new Dictionary<string, ActorPart>();

    public Dictionary<string, ActorSocket> Sockets = new Dictionary<string, ActorSocket>();

    public List<ActorLod> Lods = new List<ActorLod>();

    public CharacterIk Ik = new CharacterIk();

    public Dictionary<string, ActorJiggle> Jiggle = new Dictionary<string, ActorJiggle>();

    public Dictionary<string, ActorImpulse> Impulses = new Dictionary<string, ActorImpulse>();

    public ActorBounds Bounds = new ActorBounds();

    public ActorSkinning Skinning = new ActorSkinning();

    /// <summary>The file as the Framework and the Character extension read it.</summary>
    public static CharacterFile From(ActorFile actor, CharacterBlocks blocks, CharacterPrototype? prototype)
    {
        CharacterFile file = new CharacterFile();
        file.Extends = actor.Extends;
        file.Prototype = prototype;
        file.Skeleton = actor.Skeleton;
        file.Setup = actor.Setup;
        file.Motions = actor.Motions;
        file.Style = blocks.Style;
        file.Parts = actor.Parts;
        file.Sockets = actor.Sockets;
        file.Lods = actor.Lods;
        file.Ik.Limbs = actor.Ik.Limbs;
        file.Ik.AnimationDriven = actor.Ik.AnimationDriven;
        file.Ik.Look = actor.Ik.Look;
        if (blocks.Feet is not null)
        {
            file.Ik.Feet = blocks.Feet;
        }

        file.Jiggle = actor.Jiggle;
        file.Impulses = actor.Impulses;
        file.Bounds = actor.Bounds;
        file.Skinning = actor.Skinning;
        return file;
    }

    /// <summary>The mesh of the first skin part that names one, the character's body; empty when none does.</summary>
    public string FindBody()
    {
        foreach (ActorPart part in Parts.Values)
        {
            if (part.Kind == ActorPartKind.Skin && part.Mesh.Length > 0)
            {
                return part.Mesh;
            }
        }

        return "";
    }
}
