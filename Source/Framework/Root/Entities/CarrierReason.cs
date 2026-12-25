using System;

namespace Straylight.Framework.Entities;

/// <summary>Why an entity moves by itself, as flags: whoever moves it tells its own reason, so that taking one away leaves the others.</summary>
[Flags]
public enum CarrierReason : byte
{
    None = 0,

    /// <summary>It has a body that isn't static.</summary>
    Body = 1,

    /// <summary>It has an animator.</summary>
    Animator = 2,

    /// <summary>It walks.</summary>
    Mover = 4,

    /// <summary>Code sets its place as the game runs, as a wheel's.</summary>
    Code = 8,
}
