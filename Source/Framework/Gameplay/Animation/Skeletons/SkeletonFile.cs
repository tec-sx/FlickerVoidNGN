using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using System.Text.Json;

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
    /// of the character's own bones, so one clip fits bodies of other proportions.
    /// </summary>
    public List<string> Translated = new List<string> { "root", "pelvis", "ik_*" };

    /// <summary>Reads a file's text; a joint with no name throws <see cref="InvalidDataException"/>.</summary>
    public static SkeletonFile Read(Stream file, string path)
    {
        using (JsonDocument document = AnimationJson.Parse(file, path))
        {
            return Read(document.RootElement, path);
        }
    }

    public static SkeletonFile Read(JsonElement data, string path)
    {
        SkeletonFile skeleton = new SkeletonFile();
        JsonElement joints;
        if (AnimationJson.TryGetArray(data, "joints", out joints))
        {
            foreach (JsonElement row in joints.EnumerateArray())
            {
                string? name = AnimationJson.ReadOptionalString(row, "name");
                if (name is null)
                {
                    throw new InvalidDataException(path + ": a joint has no name.");
                }

                SkeletonFileJoint joint = new SkeletonFileJoint();
                joint.Name = name;
                joint.Parent = AnimationJson.ReadOptionalString(row, "parent");
                joint.Rotation = AnimationJson.ReadQuaternion(row, "rotation", Quaternion.Identity);
                joint.Translation = AnimationJson.ReadVector3(row, "translation", Vector3.Zero);
                joint.Scale = AnimationJson.ReadVector3(row, "scale", Vector3.One);
                skeleton.Joints.Add(joint);
            }
        }

        JsonElement masks;
        if (AnimationJson.TryGetObject(data, "masks", out masks))
        {
            foreach (JsonProperty property in masks.EnumerateObject())
            {
                SkeletonFileMask mask = new SkeletonFileMask();
                mask.Branches = AnimationJson.ReadFloatMap(property.Value, "branches");
                mask.Joints = AnimationJson.ReadFloatMap(property.Value, "joints");
                skeleton.Masks[property.Name] = mask;
            }
        }

        JsonElement mirror;
        if (AnimationJson.TryGetObject(data, "mirror", out mirror))
        {
            skeleton.Mirror.Axis = (MirrorAxis)AnimationJson.ReadChoice(mirror, "axis", MirrorAxes, (int)MirrorAxis.X);
            skeleton.Mirror.Pairs = AnimationJson.ReadStringMap(mirror, "pairs");
        }

        JsonElement translated;
        if (AnimationJson.TryGetArray(data, "translated", out translated))
        {
            skeleton.Translated = AnimationJson.ReadStrings(data, "translated");
        }

        return skeleton;
    }
}
