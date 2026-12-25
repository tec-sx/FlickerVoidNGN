using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Framework.Reading;

/// <summary>Reads a condition, an effect, a node or a task through a kit's generated JSON code.</summary>
internal sealed class JsonReader<T> where T : class
{
    private readonly JsonTypeInfo<T> _json;

    public JsonReader(JsonTypeInfo<T> json)
    {
        _json = json;
    }

    public T Read(FieldReader fields)
    {
        return fields.Read(_json);
    }
}
