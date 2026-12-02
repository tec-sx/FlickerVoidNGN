using System.Text.Json;
using System.Text.Json.Serialization;

using FlickerVoid.Engine.Animation.Serialization;
using FlickerVoid.Engine.Runtime.Serialization;

namespace FlickerVoid.Engine.Animation.BlendSpaces;

/// <summary>
/// A blend space file (<c>.fvblend</c>): one to three axes, the examples placed on them, and optionally the faces between the
/// examples, each listing one example more than there are axes; without faces the examples are joined by Delaunay's.
/// Built into a <see cref="BlendSpace"/> by <see cref="BlendSpace.Build"/>.
/// </summary>
public sealed class BlendSpaceFile
{
    public const string Extension = ".fvblend";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    public List<BlendSpaceAxis> Axes { get; set; } = [];

    public List<BlendSpaceExample> Examples { get; set; } = [];

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<int[]>? Faces { get; set; }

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
