using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EditorLegacy.Assets.Tests.References;

/// <summary>A component naming a data file and the tag of an errand.</summary>
public struct Signpost
{
    public Signpost()
    {
    }

    [ContentFile(".fvdata")]
    public string Errand { get; set; } = "";

    public Tag Quest { get; set; }
}

/// <summary>A data asset with an id, naming a scene and another errand by its id.</summary>
public sealed class Errand
{
    public Tag Id { get; set; }

    [ContentFile(".fvscene")]
    public string Scene { get; set; } = "";

    public Tag Next { get; set; }
}

[JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, Converters = [typeof(TagJsonConverter)])]
[JsonSerializable(typeof(Signpost))]
[JsonSerializable(typeof(Errand))]
internal sealed partial class ReferenceIndexTestsJsonContext : JsonSerializerContext;
