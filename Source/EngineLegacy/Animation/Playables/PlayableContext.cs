using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Poses;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Playables;

/// <summary>What a playable sees while a character's scope steps or samples it: the body, a scratch pose, the parameters, the events and the root motion.</summary>
public readonly struct PlayableContext
{
    private readonly PoseGraphInstance _instance;

    internal PlayableContext(PoseGraphInstance instance)
    {
        _instance = instance;
    }

    public Body Body => _instance.Graph.Body;

    /// <summary>A pose buffer the playable may use while it samples, kept by nothing else.</summary>
    public PoseBuffer Scratch => _instance.PlayableScratch;

    internal List<PassedClipEvent> Events => _instance.EventList;

    internal List<OpenWarp> WarpList => _instance.WarpList;

    /// <summary>The value game code set for the parameter, 0 when it set none.</summary>
    public float Parameter(string name) => _instance.GetParameter(name);

    public void AddEvent(PassedClipEvent passed) => _instance.EventList.Add(passed);

    /// <summary>Opens a warp window for this update, for the graph's warp nodes.</summary>
    public void AddWarp(in OpenWarp warp) => _instance.WarpList.Add(warp);

    /// <summary>Adds a step's move of the character, weighed by the playable's share of its scope's cross-fade.</summary>
    public void AddRootMotion(in JointTransform motion) => _instance.AddRootMotion(motion);
}
