using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Characters;

/// <summary>
/// A <c>Name.fvcharacter</c> file: one character's skeleton, setup, motion maps, parts, sockets, levels of detail, IK, jiggle,
/// impulses, bounds and skinning, CRYENGINE's chrparams and character definition in one. A file can extend another and keep only
/// what differs; <see cref="CharacterFiles"/> lays it over its parents.
/// </summary>
public sealed class CharacterFile
{
    public const string Extension = ".fvcharacter";

    /// <summary>The format this engine writes and the newest it reads.</summary>
    public const int CurrentFormat = 1;

    /// <summary>The property a character file names its format with.</summary>
    public const string FormatProperty = "$format";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    /// <summary>The format the file was written in, so a newer engine can upgrade it.</summary>
    [JsonPropertyName(FormatProperty)]
    public int Format { get; set; } = CurrentFormat;

    /// <summary>The character file this one extends; empty for none.</summary>
    [ContentFile(Extension)]
    public string Extends { get; set; } = "";

    /// <summary>The settings the character's body and clips were generated from; null for a character with a model of its own.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public CharacterPrototype? Prototype { get; set; }

    /// <summary>The skeleton the character is posed on (<c>.fvskeleton</c>).</summary>
    [ContentFile(SkeletonFile.Extension)]
    public string Skeleton { get; set; } = "";

    /// <summary>The animation setup (<c>.fvanim</c>) the character plays.</summary>
    [ContentFile(PoseGraphFile.Extension)]
    public string Setup { get; set; } = "";

    /// <summary>The motion maps (<c>.fvmotions</c>), the first one asked first.</summary>
    public List<string> Motions { get; set; } = [];

    /// <summary>How the character walks, which a setup's locomotion style node lays over its clips; none walks as animated.</summary>
    public StyleChoice? Style { get; set; }

    /// <summary>The meshes and shapes the character is made of, by name: skins, things hung on joints and proxies.</summary>
    public Dictionary<string, CharacterPart> Parts { get; set; } = [];

    /// <summary>Named places on joints that things are hung from, such as <c>Hand.Right</c>.</summary>
    public Dictionary<string, CharacterSocket> Sockets { get; set; } = [];

    /// <summary>The levels of detail after the full one, nearest first.</summary>
    public List<CharacterLod> Lods { get; set; } = [];

    public CharacterIk Ik { get; set; } = new();

    /// <summary>The simulated joint chains, by name, such as a braid or a coat's tail.</summary>
    public Dictionary<string, CharacterJiggle> Jiggle { get; set; } = [];

    /// <summary>Kicks that travel through joints, such as a hit or a flinch, by name.</summary>
    public Dictionary<string, CharacterImpulse> Impulses { get; set; } = [];

    public CharacterBounds Bounds { get; set; } = new();

    public CharacterSkinning Skinning { get; set; } = new();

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
}
