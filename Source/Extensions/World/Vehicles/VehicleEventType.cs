namespace Straylight.Extensions.Vehicles;

/// <summary>What befell a vehicle.</summary>
public enum VehicleEventType : byte
{
    /// <summary>Someone sat in it, or left it.</summary>
    Entered,
    Left,

    /// <summary>Someone wished to leave and there is nowhere to stand.</summary>
    Blocked,

    /// <summary>Something met it hard enough to harm it.</summary>
    Crashed,

    /// <summary>A side of it became dented.</summary>
    Dented,

    /// <summary>A part came off.</summary>
    PartLost,

    /// <summary>It came to lie on its side or its roof, or stands on its wheels again.</summary>
    TurnedOver,
    Righted,
}
