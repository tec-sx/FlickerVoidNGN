namespace Straylight.Framework.Navigation.Movers;

/// <summary>
/// What a mover is doing: standing, walking a path, steered by hand, turning to face a point, stopped with no way on, waiting on its
/// way at a link, or moved off the ground by who carries it.
/// </summary>
public enum MoverStateType : byte
{
    Idle,
    Walking,
    Steered,
    Turning,
    Blocked,
    AtLink,
    Off,
}
