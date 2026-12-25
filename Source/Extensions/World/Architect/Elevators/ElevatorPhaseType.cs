namespace Straylight.Extensions.Architect.Elevators;

/// <summary>What a lift is doing: standing with its doors shut, opening them, standing open, shutting them, or on its way.</summary>
public enum ElevatorPhaseType : byte
{
    Resting,
    Opening,
    Open,
    Closing,
    Moving,
}
