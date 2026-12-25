namespace Straylight.Extensions.Senses.Probing;

/// <summary>Somebody who is not there: how it goes and what it wears, for asking what would be noticed of it.</summary>
public struct StandIn
{
    /// <summary>In metres a second; 0 stands still.</summary>
    public float Speed;

    /// <summary>Where the eyes look for it, in metres over the ground.</summary>
    public float Height;

    /// <summary>What it wears of <see cref="SensesSettings.Wear"/>, bit i for the piece i.</summary>
    public ulong Wears;
}
