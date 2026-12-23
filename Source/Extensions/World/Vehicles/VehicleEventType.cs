namespace Straylight.Extensions.Vehicles;

/// <summary>What befell a vehicle.</summary>
public enum VehicleEventType : byte
{
    /// <summary>Someone sat in it, or left it.</summary>
    Entered,
    Left,

    /// <summary>Someone wished to leave and there is nowhere to stand.</summary>
    Blocked,

    /// <summary>It stands at the end of its route, whose rail is told as who.</summary>
    Arrived,

    /// <summary>Something met it hard enough to harm it.</summary>
    Crashed,

    /// <summary>A side of it became dented.</summary>
    Dented,

    /// <summary>A part came off.</summary>
    PartLost,

    /// <summary>It came to lie on its side or its roof, or stands on its wheels again.</summary>
    TurnedOver,
    Righted,

    /// <summary>It stands deeper in water than it wades, and its engine is out.</summary>
    Flooded,

    /// <summary>It took a trailer on its hitch, told as who, or let it go.</summary>
    Hitched,
    Unhitched,
}
