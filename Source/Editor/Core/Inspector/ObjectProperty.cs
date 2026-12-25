using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// One property of a settings object, such as a lighting mood, read and written in place through its source-generated metadata;
/// <paramref name="changed"/> runs after each write.
/// </summary>
public sealed class ObjectProperty(object target, JsonPropertyInfo property, Action changed) : IEditableValue
{
    public string Label { get; } = DisplayNames.FromIdentifier(property.Name);

    public Type Type => property.PropertyType;

    public JsonPropertyInfo Info => property;

    public bool CanWrite => property.Set is not null;

    public bool AcceptsNull => property.IsSetNullable;

    public TAttribute? GetAttribute<TAttribute>()
        where TAttribute : Attribute
    {
        return PropertyAttributes.Find<TAttribute>(property);
    }

    public JsonSerializerOptions Options => property.Options;

    public object? Get() => property.Get!(target);

    public void Set(object? value)
    {
        property.Set!(target, value);
        changed();
    }

    public string ToJson(object? value)
    {
        JsonTypeInfo typeInfo = property.Options.GetTypeInfo(Type);
        return JsonSerializer.Serialize(value, typeInfo);
    }
}
