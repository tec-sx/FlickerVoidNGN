using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.EngineLegacy.Animation.Clips;
using FlickerVoid.EngineLegacy.Animation.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

/// <summary>
/// A blend space file (<c>.fvblend</c>): one to three axes, the examples placed on them, and optionally the faces between the
/// examples, each listing one example more than there are axes; without faces the examples are joined by Delaunay's. Its grid,
/// sync, phases and root motion say how it weighs and plays. Built into a <see cref="BlendSpace"/> by <see cref="BlendSpace.Build"/>.
/// </summary>
public sealed class BlendSpaceFile
{
    public const string Extension = ".fvblend";

    /// <summary>The phases measured from the clips' foot plants rather than their events.</summary>
    public const string Footsteps = "Footsteps";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    public List<BlendSpaceAxis> Axes { get; set; } = [];

    public List<BlendSpaceExample> Examples { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Faces { get; set; }

    /// <summary>The grid's divisions of each axis, its lines no further apart than one; null or a missing axis for the default.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int>? Grid { get; set; }

    public BlendSpaceSync Sync { get; set; }

    /// <summary>The phase markers of <see cref="BlendSpaceSync.Phase"/>: <see cref="Footsteps"/>, or the start of the names of the clips' events.</summary>
    public string Phases { get; set; } = Footsteps;

    /// <summary>What the clips' root motion does, in place of each clip's own; null keeps each clip's.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public RootMotionMode? RootMotion { get; set; }

    /// <summary>The blend space in the stream's JSON; throws <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static BlendSpaceFile Read(string path, Stream stream)
    {
        try
        {
            return JsonSerializer.Deserialize(stream, AnimationJsonContext.Default.BlendSpaceFile) ?? throw new InvalidDataException($"{path} holds no blend space.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"{path} can't be read: {exception.Message}", exception);
        }
    }
}
