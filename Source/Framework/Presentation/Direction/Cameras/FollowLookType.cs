namespace Straylight.Framework.Presentation.Direction.Cameras;

/// <summary>Which way a follower turns: as it is, toward its target, or with its target's own turn.</summary>
public enum FollowLookType : byte
{
    None,
    AtTarget,
    WithTarget,
}
