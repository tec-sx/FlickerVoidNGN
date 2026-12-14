using FlickerVoid.EngineLegacy.Animation.BlendSpaces;
using FlickerVoid.EngineLegacy.Animation.Characters;
using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Graphs;
using FlickerVoid.EngineLegacy.Animation.Playables;
using FlickerVoid.EngineLegacy.Animation.Procedural;
using FlickerVoid.EngineLegacy.Animation.Skeletons;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// What every character of one setup on one mesh shares: the setup's graph compiled for the body on the mesh's rig, the binding
/// that skins the rig from the body's poses, where the rig's skin reaches, each clip or blend space played in a scope, bound
/// to the body the first time it is played, and the procedural set-up of each character file played on it.
/// </summary>
internal sealed class CharacterSetup
{
    private readonly IAnimationAssets _assets;
    private readonly Dictionary<string, BoundPlayable?> _playables = new(StringComparer.Ordinal);
    private readonly Dictionary<string, CharacterRig> _rigs = new(ContentManager.PathComparer);

    public CharacterSetup(PoseGraph graph, RigBinding binding, IAnimationAssets assets)
    {
        Graph = graph;
        Binding = binding;
        _assets = assets;
        Reach = new SkinReach(binding.Rig);
        Scaled = binding.IsScaled || graph.ScalesJoints;
    }

    public PoseGraph Graph { get; }

    public Body Body => Graph.Body;

    public RigBinding Binding { get; }

    public SkinReach Reach { get; }

    /// <summary>Whether the rig, the body or the graph's own clips scale a joint, so the characters' skins need their scales.</summary>
    public bool Scaled { get; }

    /// <summary>The clip, model take or blend space at the path bound to the body; null when the path names nothing to play.</summary>
    public BoundPlayable? FindPlayable(string path)
    {
        if (!_playables.TryGetValue(path, out BoundPlayable? playable))
        {
            playable = Bind(path);
            _playables.Add(path, playable);
        }

        return playable;
    }

    /// <summary>The character file's procedural set-up on the body, found the first time the file at <paramref name="path"/> is played on it.</summary>
    public CharacterRig FindRig(string path, CharacterFile file, out bool made)
    {
        made = !_rigs.TryGetValue(path, out CharacterRig? rig);
        if (rig is null)
        {
            rig = CharacterRig.Build(file, Body);
            _rigs.Add(path, rig);
        }

        return rig;
    }

    private BoundPlayable? Bind(string path)
    {
        if (path.EndsWith(BlendSpaceFile.Extension, StringComparison.OrdinalIgnoreCase))
        {
            BlendSpace? space = _assets.FindBlendSpace(path);
            if (space is null)
            {
                return null;
            }

            BlendSpaceBinding spaceBinding = new(space, Body);
            BlendSpacePlayable blended = new(spaceBinding);
            bool scales = space.ScalesJoints();
            return new BoundPlayable(blended, scales);
        }

        Clip? clip = _assets.FindClip(path);
        if (clip is null)
        {
            return null;
        }

        ClipBinding binding = new(clip, Body);
        ClipPlayable played = new(binding);
        bool scaled = clip.ScalesJoints();
        return new BoundPlayable(played, scaled);
    }
}
