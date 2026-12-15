using System;
using System.IO;

using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Skeletons;

/// <summary>
/// A skinned model's rig, as the content build bakes it beside the model (<c>Name.fvrig</c>): its joints, each after its parent,
/// in the order its skin names them; their rest pose in parent space; the inverse of each joint's place in the model's bind pose,
/// which takes a vertex from the bind pose into the joint's space; how far each joint's skin reaches; the names of the model's
/// morphs, which a body on the rig has channels for; the model's own takes, compressed; and the skeleton its import settings pose
/// it on.
/// </summary>
public sealed class Rig
{
    public const string Extension = ".fvrig";

    public required string[] Names { get; init; }

    /// <summary>Each joint's parent, -1 for a root, always before it.</summary>
    public required int[] Parents { get; init; }

    public required JointTransform[] Rest { get; init; }

    public required JointTransform[] InverseBinds { get; init; }

    /// <summary>
    /// How far each joint's skin reaches in the bind pose: the distance from the joint to the farthest vertex it weighs, 0 for a
    /// joint that weighs none, so a posed skin is bounded by a sphere about each joint. Empty when it was never measured.
    /// </summary>
    public float[] Radii { get; init; } = Array.Empty<float>();

    /// <summary>The model's morphs in its own order, which a pose weighs in that order; their curves in a take are named after them.</summary>
    public string[] Morphs { get; init; } = Array.Empty<string>();

    public Clip[] Takes { get; init; } = Array.Empty<Clip>();

    /// <summary>The skeleton (<c>.fvskeleton</c>) a character on the mesh is posed on when neither its animator nor its setup names one; empty for its own joints.</summary>
    public string Skeleton { get; init; } = "";

    public int JointCount
    {
        get
        {
            return Names.Length;
        }
    }

    /// <summary>The rig's file beside a model: <c>Fox.glb</c>'s is <c>Fox.fvrig</c>.</summary>
    public static string GetPath(string model)
    {
        return Path.ChangeExtension(model, Extension);
    }

    /// <summary>The same rig with the skin's reach measured.</summary>
    public Rig WithRadii(float[] radii)
    {
        return new Rig { Names = Names, Parents = Parents, Rest = Rest, InverseBinds = InverseBinds, Radii = radii, Morphs = Morphs, Takes = Takes, Skeleton = Skeleton };
    }

    /// <summary>The same rig posed on the skeleton.</summary>
    public Rig WithSkeleton(string skeleton)
    {
        return new Rig { Names = Names, Parents = Parents, Rest = Rest, InverseBinds = InverseBinds, Radii = Radii, Morphs = Morphs, Takes = Takes, Skeleton = skeleton };
    }

    /// <summary>The take of that name, or the first take for none; null when there is no such take.</summary>
    public Clip? FindTake(string? name)
    {
        if (name is null)
        {
            if (Takes.Length == 0)
            {
                return null;
            }

            return Takes[0];
        }

        for (int i = 0; i < Takes.Length; i++)
        {
            if (Takes[i].Name == name)
            {
                return Takes[i];
            }
        }

        return null;
    }
}
