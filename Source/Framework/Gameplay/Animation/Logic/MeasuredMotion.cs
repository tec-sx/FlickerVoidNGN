namespace Straylight.Framework.Gameplay.Animation.Logic;

/// <summary>How the character was measured to move this frame: its speed along the ground, the degrees from ahead it goes and the degrees a second it turns.</summary>
internal readonly struct MeasuredMotion
{
    public readonly float Speed;

    public readonly float Direction;

    public readonly float TurnRate;

    public MeasuredMotion(float speed, float direction, float turnRate)
    {
        Speed = speed;
        Direction = direction;
        TurnRate = turnRate;
    }
}
