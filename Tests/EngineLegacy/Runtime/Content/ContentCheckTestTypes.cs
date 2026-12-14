using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

/// <summary>A component naming an entity of its scene and a content file, as module components do.</summary>
public struct Signpost
{
    public Signpost()
    {
    }

    [EntityReference]
    public string Target { get; set; } = "";

    [ContentFile(".fvdata")]
    public string Note { get; set; } = "";
}

/// <summary>A data asset naming content files deep in polymorphic values.</summary>
public sealed class Journey
{
    public LocalizedText Title { get; set; } = new();

    public List<Leg> Legs { get; set; } = [];
}

public abstract class Leg;

public sealed class WalkLeg : Leg
{
    [ContentFile(".fvscene")]
    public string Scene { get; set; } = "";
}

/// <summary>A table row naming a content file.</summary>
public sealed class FareRow
{
    public int Price { get; set; }

    [ContentFile(".fvdata", DataType = "journey")]
    public string Journey { get; set; } = "";
}

/// <summary>A file kind a module registers (<c>.fvtrail</c>), holding one value, which says it goes nowhere without a journey.</summary>
public sealed class Trail : ICheckedContent
{
    [ContentFile(".fvdata")]
    public string Journey { get; set; } = "";

    public void Check(ICollection<string> problems)
    {
        if (Journey.Length == 0)
        {
            problems.Add("The trail goes nowhere.");
        }
    }
}

/// <summary>A data asset of another type than a journey.</summary>
public sealed class Toll
{
    public int Price { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)]
[JsonSerializable(typeof(Signpost))]
[JsonSerializable(typeof(Journey))]
[JsonSerializable(typeof(WalkLeg))]
[JsonSerializable(typeof(FareRow))]
[JsonSerializable(typeof(Trail))]
[JsonSerializable(typeof(Toll))]
internal sealed partial class ContentCheckTestsJsonContext : JsonSerializerContext;
