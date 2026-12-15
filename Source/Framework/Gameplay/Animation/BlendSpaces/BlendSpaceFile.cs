using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// A blend space file (<c>.slblend</c>): one to three axes, the examples placed on them, and optionally the faces between the
/// examples, each listing one example more than there are axes; without faces the examples are joined by Delaunay's. Its grid,
/// sync, phases and root motion say how it weighs and plays. Built into a <see cref="BlendSpace"/> by <see cref="BlendSpace.Build"/>.
/// </summary>
public sealed class BlendSpaceFile : IAnimationData
{
    public const string Extension = ".slblend";

    /// <summary>The phases measured from the clips' foot plants rather than their events.</summary>
    public const string Footsteps = "Footsteps";

    public List<BlendSpaceAxis> Axes = new List<BlendSpaceAxis>();

    public List<BlendSpaceExample> Examples = new List<BlendSpaceExample>();

    public List<int[]>? Faces;

    /// <summary>The grid's divisions of each axis, its lines no further apart than one; null or a missing axis for the default.</summary>
    public List<int>? Grid;

    public BlendSpaceSync Sync;

    /// <summary>The phase markers of <see cref="BlendSpaceSync.Phase"/>: the name of registered phases (<see cref="ClipPhases"/>), such as <see cref="Footsteps"/>, or the start of the names of the clips' events.</summary>
    public string Phases = Footsteps;

    /// <summary>What the clips' root motion does, in place of each clip's own; null keeps each clip's.</summary>
    public RootMotionMode? RootMotion;

    /// <summary>The blend space in the file: a file that is not JSON throws <see cref="InvalidDataException"/>; what in it can't be read is the reader's problems.</summary>
    public static BlendSpaceFile Read(Stream file, AnimationReader reader)
    {
        return reader.ReadFile<BlendSpaceFile>(file);
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Axes = reader.ReadObjects(data, "axes", Axes);
        Examples = reader.ReadObjects(data, "examples", Examples);
        Faces = reader.ReadIntArrayList(data, "faces", Faces);
        Grid = reader.ReadIntList(data, "grid", Grid);
        Sync = reader.ReadEnum(data, "sync", Sync);
        Phases = reader.ReadString(data, "phases", Phases);
        RootMotion = reader.ReadOptionalEnum(data, "rootMotion", RootMotion);
    }
}
