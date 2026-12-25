namespace Straylight.Extensions.Architect.Elevators;

/// <summary>What an effect does with a lift: calls it, sends somebody by it, or switches it or one of its stops on or off.</summary>
public enum ElevatorEffectType : byte
{
    Call,
    Ride,
    Enable,
}
