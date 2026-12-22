using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Procedural;

namespace Straylight.Framework.Gameplay.Animation.Traits;

/// <summary>
/// What an extension adds to every actor: its own blocks of the actor file (and maybe a kind of actor file of its own), what it finds on the body from them,
/// shared by every animator of the file on that body, what each animator keeps of it, and its work before an animator is posed. Registered with <see cref="AnimationTypes.RegisterTrait"/>, which gives it the slot files, rigs and
/// animators keep its objects in; its nodes read them by that slot.
/// </summary>
public abstract class ActorTrait
{
    protected ActorTrait(string name)
    {
        Name = name;
        FileType = "";
    }

    /// <summary>A trait bringing its own kind of actor file, as <c>.slcharacter</c>, read as any actor file is.</summary>
    protected ActorTrait(string name, string fileType)
    {
        Name = name;
        FileType = fileType;
    }

    public readonly string Name;

    /// <summary>The extension of the actor files it brings, with its dot; empty for none.</summary>
    public readonly string FileType;

    /// <summary>Where files, rigs and animators keep its objects, given when it is registered; -1 before.</summary>
    public int Slot { get; internal set; } = -1;

    /// <summary>Its part of the actor file, read from the file with what it extends laid beneath; null when the file has none of its blocks.</summary>
    public abstract object? Read(JsonElement data, AnimationReader reader);

    /// <summary>
    /// What it finds on the rig's body from its part of the file, shared by every animator of the file on that body; null for
    /// nothing. What the body lacks it tells by <see cref="ActorRig.AddProblem"/>.
    /// </summary>
    public abstract object? Build(object part, ActorRig rig);

    /// <summary>What one animator keeps of it, made once with the animator from the rig's part; null for nothing.</summary>
    public virtual object? Create(object rig)
    {
        return null;
    }

    /// <summary>
    /// Works for an animator about to be posed this frame, after it took its place, values and targets, on a worker beside those of
    /// other animators, so it only reads the game and writes what the animator keeps of it; when a node of its graph needs the trait (<see cref="GraphNode.NeededTrait"/>) and runs at its level of detail and on or off
    /// screen as it is; given the rig's part and what the animator keeps of it.
    /// </summary>
    public virtual void Prepare(PoseGraphInstance instance, object rig, object? state)
    {
    }
}
