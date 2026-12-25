using System.Text;
using System.Text.Json;
using Straylight.Extensions.Vehicles.Files;

namespace Straylight.Extensions.Vehicles.Tests.Files;

/// <summary>Reads vehicle files from text or from the presets built beside the tests, gathering what is told of them.</summary>
public sealed class VehicleFileTestsBuilder
{
    /// <summary>The least that makes a vehicle: a box on four wheels.</summary>
    public const string Box = """
        {
          "mass": 1000, "centerOfMass": [0, 0.5, 0],
          "materials": { "paint": { "file": "Paint.slmat" } },
          "hull": [ { "box": [1.6, 1, 3.6], "position": [0, 0.2, 0] } ],
          "parts": [ { "id": "body", "pieces": [ { "box": [1.6, 1, 3.6], "position": [0, 0.2, 0], "material": "paint" } ] } ],
          "wheels": { "radius": 0.3, "width": 0.2, "axles": [ { "z": 1.2, "halfTrack": 0.7, "steer": 35, "driven": true, "brake": 1400 }, { "z": -1.2, "halfTrack": 0.7, "brake": 800, "handBrake": 2500 } ] },
          "drive": { "torque": 190 },
          "seats": [ { "id": "Driver", "drives": true, "sit": [0.4, 0.5, 0] } ]
        }
        """;

    public List<string> Problems { get; } = new List<string>();

    public static string ReadPreset(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Content", "Extensions", "Vehicles", name + VehicleFile.Extension);
        return File.ReadAllText(path);
    }

    public VehicleFile? Read(string json)
    {
        using JsonDocument document = JsonDocument.Parse(json);
        return VehicleFile.Read(document.RootElement, "Test.slvehicle", Problems);
    }

    public static string Write(VehicleFile file)
    {
        using MemoryStream stream = new MemoryStream();
        using (Utf8JsonWriter writer = new Utf8JsonWriter(stream))
        {
            file.Write(writer);
        }

        return Encoding.UTF8.GetString(stream.ToArray());
    }
}
