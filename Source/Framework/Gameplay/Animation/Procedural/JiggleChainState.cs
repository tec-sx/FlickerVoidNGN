using System.Numerics;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>
/// One character's simulation of one jiggle chain: for each joint the tip of its bone in the world, now and a step before, which
/// joint the tip is (-1 for a tip beyond the last joint), which joint of the chain the bone hangs from (-1 for one the animation
/// places), the time not yet stepped, and the cut it started after.
/// </summary>
internal sealed class JiggleChainState
{
    private readonly int _joints;
    public readonly Vector3[] Current;

    public readonly Vector3[] Previous;

    public readonly int[] Tips;

    public readonly int[] HangsFrom;

    public float Time;

    public bool Started;

    public int Cut;

    public Vector3 Place;

    public JiggleChainState(int joints)
    {
        _joints = joints;
        Current = new Vector3[_joints];
        Previous = new Vector3[_joints];
        Tips = new int[_joints];
        HangsFrom = new int[_joints];
    }
}
