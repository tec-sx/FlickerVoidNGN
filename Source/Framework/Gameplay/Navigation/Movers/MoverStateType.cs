namespace Straylight.Framework.Gameplay.Navigation.Movers;

/// <summary>What a mover is doing: standing, walking a path, steered by hand, turning to face a point, or stopped with no way on.</summary>
public enum MoverStateType : byte
{
    Idle,
    Walking,
    Steered,
    Turning,
    Blocked,
}
