using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EngineLegacy.Animation.Animators;

/// <summary>
/// What every mesh playing a rig's own takes shares: the rig as its own skeleton and body, with a channel for each of the model's
/// morphs, the binding that skins it, where its skin reaches, and each take bound to the body, made the first time it is played,
/// with whether it scales a joint.
/// </summary>
internal sealed class RigPlayback
{
    private readonly Dictionary<string, PlayedTake?> _takes = new(StringComparer.Ordinal);
    private PlayedTake? _first;

    public RigPlayback(Rig rig)
    {
        Rig = rig;
        Skeleton = Skeleton.FromRig(rig.Names, rig.Parents, rig.Rest);
        Body = new Body(Skeleton, rig.Rest, rig.Morphs);
        Binding = new RigBinding(rig, Skeleton);
        Reach = new SkinReach(rig);
    }

    public Rig Rig { get; }

    public Skeleton Skeleton { get; }

    public Body Body { get; }

    public RigBinding Binding { get; }

    public SkinReach Reach { get; }

    /// <summary>The take of that name bound to the body, the first take for none, or null when there is no such take.</summary>
    public PlayedTake? FindTake(string? name)
    {
        if (name is null)
        {
            if (_first is null)
            {
                Clip? first = Rig.FindTake(null);
                _first = Bind(first);
            }

            return _first;
        }

        if (!_takes.TryGetValue(name, out PlayedTake? take))
        {
            Clip? found = Rig.FindTake(name);
            take = Bind(found);
            _takes[name] = take;
        }

        return take;
    }

    /// <summary>The clip bound to the body, for a clip in memory played in place of a take.</summary>
    public PlayedTake? Bind(Clip? clip)
    {
        if (clip is null)
        {
            return null;
        }

        ClipBinding binding = new(clip, Body);
        bool scaled = Binding.IsScaled || clip.ScalesJoints();
        return new PlayedTake(binding, scaled);
    }
}
