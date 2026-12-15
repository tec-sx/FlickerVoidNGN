using System.Collections.Generic;
using System.Text.Json;

using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Skeletons;

namespace Straylight.Framework.Gameplay.Animation.Characters;

/// <summary>
/// A <c>Name.fvcharacter</c> file: one character's skeleton, setup, motion maps, parts, sockets, levels of detail, IK, jiggle,
/// impulses, bounds and skinning, CRYENGINE's chrparams and character definition in one. A file can extend another and keep only
/// what differs; <see cref="CharacterFiles"/> lays it over its parents.
/// </summary>
public sealed class CharacterFile : IAnimationData
{
    public const string Extension = ".fvcharacter";

    /// <summary>The newest format the Framework reads.</summary>
    public const int CurrentFormat = 1;

    /// <summary>The property a character file names its format with.</summary>
    public const string FormatProperty = "$format";

    /// <summary>The format the file was written in.</summary>
    public int Format = CurrentFormat;

    /// <summary>The character file this one extends; empty for none.</summary>
    public string Extends = "";

    /// <summary>The skeleton the character is posed on (<c>.fvskeleton</c>).</summary>
    public string Skeleton = "";

    /// <summary>The animation setup (<c>.fvanim</c>) the character plays.</summary>
    public string Setup = "";

    /// <summary>The motion maps (<c>.fvmotions</c>), the first one asked first.</summary>
    public List<string> Motions = new List<string>();

    /// <summary>How the character walks, which a setup's locomotion style node lays over its clips; none walks as animated.</summary>
    public StyleChoice? Style;

    /// <summary>The meshes and shapes the character is made of, by name: skins, things hung on joints and proxies.</summary>
    public Dictionary<string, CharacterPart> Parts = new Dictionary<string, CharacterPart>();

    /// <summary>Named places on joints that things are hung from, such as <c>Hand.Right</c>.</summary>
    public Dictionary<string, CharacterSocket> Sockets = new Dictionary<string, CharacterSocket>();

    /// <summary>The levels of detail after the full one, nearest first.</summary>
    public List<CharacterLod> Lods = new List<CharacterLod>();

    public CharacterIk Ik = new CharacterIk();

    /// <summary>The simulated joint chains, by name, such as a braid or a coat's tail.</summary>
    public Dictionary<string, CharacterJiggle> Jiggle = new Dictionary<string, CharacterJiggle>();

    /// <summary>Kicks that travel through joints, such as a hit or a flinch, by name.</summary>
    public Dictionary<string, CharacterImpulse> Impulses = new Dictionary<string, CharacterImpulse>();

    public CharacterBounds Bounds = new CharacterBounds();

    public CharacterSkinning Skinning = new CharacterSkinning();

    /// <summary>The mesh of the first skin part that names one, the character's body; empty when none does.</summary>
    public string FindBody()
    {
        foreach (CharacterPart part in Parts.Values)
        {
            if (part.Kind == CharacterPartKind.Skin && part.Mesh.Length > 0)
            {
                return part.Mesh;
            }
        }

        return "";
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Format = reader.ReadInt(data, FormatProperty, Format);
        Extends = reader.ReadString(data, "extends", Extends);
        Skeleton = reader.ReadString(data, "skeleton", Skeleton);
        Setup = reader.ReadString(data, "setup", Setup);
        Motions = reader.ReadStringList(data, "motions", Motions);
        Style = reader.ReadOptionalObject(data, "style", Style);
        Parts = reader.ReadObjectMap(data, "parts", Parts);
        Sockets = reader.ReadObjectMap(data, "sockets", Sockets);
        Lods = reader.ReadObjects(data, "lods", Lods);
        Ik = reader.ReadObject(data, "ik", Ik);
        Jiggle = reader.ReadObjectMap(data, "jiggle", Jiggle);
        Impulses = reader.ReadObjectMap(data, "impulses", Impulses);
        Bounds = reader.ReadObject(data, "bounds", Bounds);
        Skinning = reader.ReadObject(data, "skinning", Skinning);
    }
}
