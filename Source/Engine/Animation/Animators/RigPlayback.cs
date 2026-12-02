using FlickerVoid.Engine.Animation.Clips;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Engine.Animation.Animators;

/// <summary>
/// What every mesh playing a rig's own takes shares: the rig as its own skeleton and body, the binding that skins it, and each
/// take bound to the body, made the first time it is played, with whether it scales a joint.
/// </summary>
internal sealed class RigPlayback
{
    private readonly Dictionary<string, PlayedTake?> _takes = new(StringComparer.Ordinal);
    private PlayedTake? _first;

    public RigPlayback(Rig rig)
    {
        Rig = rig;
        Skeleton = Skeleton.FromRig(rig.Names, rig.Parents, rig.Rest);
        Body = new Body(Skeleton, rig.Rest);
        Binding = new RigBinding(rig, Skeleton);
    }

    public Rig Rig { get; }

    public Skeleton Skeleton { get; }

    public Body Body { get; }

    public RigBinding Binding { get; }

    /// <summary>The take of that name bound to the body, the first take for none, or null when there is no such take.</summary>
    public PlayedTake? FindTake(string? name)
    {
        if (name is null)
        {
            _first ??= Bind(Rig.FindTake(null));
            return _first;
        }

        if (!_takes.TryGetValue(name, out PlayedTake? take))
        {
            take = Bind(Rig.FindTake(name));
            _takes[name] = take;
        }

        return take;
    }

    private PlayedTake? Bind(Clip? clip)
    {
        if (clip is null)
        {
            return null;
        }

        ClipBinding binding = new(clip, Body);
        bool scaled = Binding.IsScaled || ScalesJoints(clip);
        return new PlayedTake(binding, scaled);
    }

    private static bool ScalesJoints(Clip clip)
    {
        for (int joint = 0; joint < clip.Joints.Length; joint++)
        {
            if (clip.GetKind(joint, TrackPart.Scale) != TrackKind.Rest)
            {
                return true;
            }
        }

        return false;
    }
}
