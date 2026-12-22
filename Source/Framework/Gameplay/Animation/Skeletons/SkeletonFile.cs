using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A <c>Name.slskeleton</c> file: the joints in parent-first order with their rest pose, the named masks that pick parts of
/// the body with soft weights, how the joints mirror, and which joints take their clips' translations. <see cref="Skeleton"/>
/// reads it.
/// </summary>
public sealed class SkeletonFile
{
    public const string Extension = ".slskeleton";

    private static readonly string[] MirrorAxes = new string[] { "X", "Y", "Z" };

    /// <summary>Every joint after its parent; the first has none.</summary>
    public List<SkeletonFileJoint> Joints = new List<SkeletonFileJoint>();

    /// <summary>Named parts of the body, such as <c>UpperBody</c>, which blends and joint levels of detail pick by name.</summary>
    public Dictionary<string, SkeletonFileMask> Masks = new Dictionary<string, SkeletonFileMask>();

    /// <summary>The mirror plane and the pairs the <c>_l</c> and <c>_r</c> endings don't find.</summary>
    public SkeletonFileMirror Mirror = new SkeletonFileMirror();

    /// <summary>
    /// The joints whose translation clips move, by name, where <c>*</c> stands for any letters; every other joint keeps the length
    /// of the actor's own bones, so one clip fits bodies of other proportions.
    /// </summary>
    public List<string> Translated = new List<string> { "root", "pelvis", "ik_*" };

    /// <summary>What was wrong in the file and what was used in its place.</summary>
    public readonly List<string> Problems = new List<string>();

    /// <summary>Reads a file's text; a joint with no name throws <see cref="InvalidDataException"/>.</summary>
    public static SkeletonFile Read(Stream file, string path)
    {
        using (JsonDocument document = AnimationJson.Parse(file, path))
        {
            SkeletonFile skeleton = new SkeletonFile();
            FieldReader fields = FieldReader.ForFile(document.RootElement, path, skeleton.Problems);
            skeleton.ReadJoints(fields, path);
            skeleton.ReadMasks(fields.Inside("masks"u8));
            skeleton.ReadMirror(fields.Inside("mirror"u8));
            JsonElement translated;
            if (fields.TryGetList("translated"u8, out translated))
            {
                skeleton.Translated.Clear();
                fields.Texts("translated"u8, skeleton.Translated);
            }

            fields.TellUnread();
            return skeleton;
        }
    }

    private void ReadJoints(FieldReader fields, string path)
    {
        JsonElement joints;
        if (!fields.TryGetList("joints"u8, out joints))
        {
            return;
        }

        foreach (JsonElement row in joints.EnumerateArray())
        {
            string? name = fields.Over(row, path + "'s joint").Text("name"u8);
            if (name is null)
            {
                throw new InvalidDataException(path + ": a joint has no name.");
            }

            FieldReader joint = fields.Over(row, path + "'s joint " + name);
            SkeletonFileJoint read = new SkeletonFileJoint();
            read.Name = name;
            read.Parent = joint.Text("parent"u8);
            read.Rotation = joint.Rotation("rotation"u8, Quaternion.Identity);
            read.Translation = joint.Vector("translation"u8, Vector3.Zero);
            read.Scale = joint.Vector("scale"u8, Vector3.One);
            if (read.Scale.X == 0 || read.Scale.Y == 0 || read.Scale.Z == 0)
            {
                joint.Tell("scale"u8, "flattens the joint to nothing, so 1 is used.");
                read.Scale = Vector3.One;
            }

            Joints.Add(read);
        }
    }

    private void ReadMasks(FieldReader fields)
    {
        if (!fields.IsObject)
        {
            return;
        }

        foreach (JsonProperty property in fields.Data.EnumerateObject())
        {
            FieldReader mask = fields.Inside(JsonMarshal.GetRawUtf8PropertyName(property));
            SkeletonFileMask read = new SkeletonFileMask();
            ReadWeights(mask.Inside("branches"u8), read.Branches);
            ReadWeights(mask.Inside("joints"u8), read.Joints);
            Masks[property.Name] = read;
        }
    }

    private static void ReadWeights(FieldReader fields, Dictionary<string, float> into)
    {
        if (!fields.IsObject)
        {
            return;
        }

        foreach (JsonProperty property in fields.Data.EnumerateObject())
        {
            into[property.Name] = fields.Number(JsonMarshal.GetRawUtf8PropertyName(property), 0, 0, 1);
        }
    }

    private void ReadMirror(FieldReader fields)
    {
        string axis = fields.Text("axis"u8, "X");
        int found = AnimationJson.FindChoice(axis, MirrorAxes, -1);
        if (found < 0)
        {
            fields.Tell("axis"u8, "'" + axis + "' is not X, Y or Z, so X is used.");
            found = (int)MirrorAxis.X;
        }

        Mirror.Axis = (MirrorAxis)found;
        FieldReader pairs = fields.Inside("pairs"u8);
        if (!pairs.IsObject)
        {
            return;
        }

        foreach (JsonProperty property in pairs.Data.EnumerateObject())
        {
            string? other = pairs.Text(JsonMarshal.GetRawUtf8PropertyName(property));
            if (other is not null)
            {
                Mirror.Pairs[property.Name] = other;
            }
        }
    }
}
