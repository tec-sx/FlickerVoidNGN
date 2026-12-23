namespace Straylight.Extensions.Architect.Elevators;

/// <summary>How far somebody is who takes a lift: on the way to its door, waiting there, stepping in, riding, or stepping out.</summary>
internal enum RiderStageType : byte
{
    Coming,
    Waiting,
    Boarding,
    Riding,
    Leaving,
}
