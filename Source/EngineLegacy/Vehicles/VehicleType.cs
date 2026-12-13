using System.Text.Json.Serialization;

namespace FlickerVoid.EngineLegacy.Vehicles;

/// <summary>What a vehicle is, which sets the wheel counts it takes.</summary>
public enum VehicleType
{
    [JsonStringEnumMemberName("car")]
    Car,

    [JsonStringEnumMemberName("motorcycle")]
    Motorcycle,

    /// <summary>Towed, never driven: it has no engine and no steering.</summary>
    [JsonStringEnumMemberName("trailer")]
    Trailer,
}
