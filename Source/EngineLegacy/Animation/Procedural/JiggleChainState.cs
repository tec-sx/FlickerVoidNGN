using System.Numerics;

namespace FlickerVoid.EngineLegacy.Animation.Procedural;

/// <summary>
/// One character's simulation of one jiggle chain: for each joint the tip of its bone in the world, now and a step before, which
/// joint the tip is (-1 for a tip beyond the last joint), which joint of the chain the bone hangs from (-1 for one the animation
/// places), the time not yet stepped, and the cut it started after.
/// </summary>
internal sealed class JiggleChainState(int joints)
{
    public Vector3[] Current { get; } = new Vector3[joints];

    public Vector3[] Previous { get; } = new Vector3[joints];

    public int[] Tips { get; } = new int[joints];

    public int[] HangsFrom { get; } = new int[joints];

    public float Time { get; set; }

    public bool Started { get; set; }

    public int Cut { get; set; }

    public Vector3 Place { get; set; }
}
