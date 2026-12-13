using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Content;

/// <summary>A component naming a data file, a list of models and tags, as module components do.</summary>
public struct Gate
{
    public Gate()
    {
    }

    [ContentFile(".fvdata")]
    public string Chore { get; set; } = "";

    [ContentFile(".glb")]
    public List<string> Meshes { get; set; } = [];

    public Tag Opens { get; set; }

    public List<Tag> Keys { get; set; } = [];

    [EntityReference]
    public string Next { get; set; } = "";
}

/// <summary>A data asset with an id, naming files and tags deep in polymorphic values, beside a text.</summary>
public sealed class Chore
{
    public Tag Id { get; set; }

    public LocalizedText Title { get; set; } = new();

    public List<ChoreStep> Steps { get; set; } = [];
}

public abstract class ChoreStep;

public sealed class VisitStep : ChoreStep
{
    [ContentFile(".fvscene")]
    public string Scene { get; set; } = "";

    public Tag Chore { get; set; }
}

/// <summary>A table row naming a content file.</summary>
public sealed class PriceRow
{
    [ContentFile(".fvdata")]
    public string Chore { get; set; } = "";
}

/// <summary>A file kind a module registers (<c>.fvroute</c>), naming a list of files.</summary>
public sealed class Route
{
    [ContentFile(".fvdata")]
    public List<string> Chores { get; set; } = [];
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(Gate))]
[JsonSerializable(typeof(Chore))]
[JsonSerializable(typeof(VisitStep))]
[JsonSerializable(typeof(PriceRow))]
[JsonSerializable(typeof(Route))]
internal sealed partial class ContentNamesTestsJsonContext : JsonSerializerContext;
