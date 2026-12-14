using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Runtime.Components;

namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>
/// Walks a content file's value by the type the game reads it with, at any depth (objects, the derived type a value names, lists
/// and dictionaries), and tells a visitor of every content file a <see cref="ContentFileAttribute"/> property names, every tag a
/// <see cref="Tag"/> value holds and every keyed text, each with the path to it inside the value joined by the separator.
/// </summary>
public sealed class ContentWalker(IContentVisitor visitor, string separator = ".")
{
    /// <summary>The path below <paramref name="at"/> to the property or entry named.</summary>
    public string Join(string at, string name)
    {
        if (at.Length == 0)
        {
            return name;
        }

        return at + separator + name;
    }

    public void Walk(JsonTypeInfo typeInfo, JsonElement value, string at)
    {
        if (typeInfo.Type == typeof(LocalizedText))
        {
            if (value.ValueKind == JsonValueKind.Object && value.Deserialize(typeInfo) is LocalizedText text)
            {
                visitor.VisitText(text, at);
            }

            return;
        }

        switch (typeInfo.Kind)
        {
            case JsonTypeInfoKind.Object when value.ValueKind == JsonValueKind.Object:
                WalkProperties(typeInfo, value, at);
                break;
            case JsonTypeInfoKind.Enumerable when value.ValueKind == JsonValueKind.Array:
                WalkItems(typeInfo, value, at);
                break;
            case JsonTypeInfoKind.Dictionary when value.ValueKind == JsonValueKind.Object:
                WalkEntries(typeInfo, value, at);
                break;
        }
    }

    private void WalkProperties(JsonTypeInfo typeInfo, JsonElement value, string at)
    {
        JsonTypeInfo shape = GetShape(typeInfo, value);
        foreach (JsonPropertyInfo property in shape.Properties)
        {
            if (!value.TryGetProperty(property.Name, out JsonElement member))
            {
                continue;
            }

            string where = Join(at, property.Name);
            if (GetContentFile(property) is { } file)
            {
                VisitFiles(member, where, file);
            }
            else if (IsTag(property.PropertyType))
            {
                VisitTag(member, where);
            }
            else if (FindTypeInfo(shape.Options, property.PropertyType) is { } memberType)
            {
                Walk(memberType, member, where);
            }
        }
    }

    private void WalkItems(JsonTypeInfo typeInfo, JsonElement value, string at)
    {
        bool tags = IsTag(typeInfo.ElementType);
        JsonTypeInfo? item = tags ? null : FindTypeInfo(typeInfo.Options, typeInfo.ElementType);
        int index = 0;
        foreach (JsonElement element in value.EnumerateArray())
        {
            string where = $"{at}[{index}]";
            if (tags)
            {
                VisitTag(element, where);
            }
            else if (item is not null)
            {
                Walk(item, element, where);
            }

            index++;
        }
    }

    private void WalkEntries(JsonTypeInfo typeInfo, JsonElement value, string at)
    {
        bool tags = IsTag(typeInfo.ElementType);
        JsonTypeInfo? entry = tags ? null : FindTypeInfo(typeInfo.Options, typeInfo.ElementType);
        foreach (JsonProperty element in value.EnumerateObject())
        {
            string where = Join(at, element.Name);
            if (tags)
            {
                VisitTag(element.Value, where);
            }
            else if (entry is not null)
            {
                Walk(entry, element.Value, where);
            }
        }
    }

    /// <summary>The file a value names, or each file a list of them names.</summary>
    private void VisitFiles(JsonElement value, string at, ContentFileAttribute wanted)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            string file = value.GetString()!;
            if (file.Length > 0)
            {
                visitor.VisitFile(file, at, wanted);
            }

            return;
        }

        if (value.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        int index = 0;
        foreach (JsonElement item in value.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.String && item.GetString() is { Length: > 0 } file)
            {
                visitor.VisitFile(file, $"{at}[{index}]", wanted);
            }

            index++;
        }
    }

    private void VisitTag(JsonElement value, string at)
    {
        if (value.ValueKind == JsonValueKind.String && value.GetString() is { Length: > 0 } tag)
        {
            visitor.VisitTag(tag, at);
        }
    }

    private static bool IsTag(Type? type)
    {
        if (type is null)
        {
            return false;
        }

        Type held = Nullable.GetUnderlyingType(type) ?? type;
        return held == typeof(Tag);
    }

    /// <summary>The type info of the derived type the value names with its type discriminator, or else the type's own.</summary>
    private static JsonTypeInfo GetShape(JsonTypeInfo typeInfo, JsonElement value)
    {
        if (typeInfo.PolymorphismOptions is not { } polymorphism)
        {
            return typeInfo;
        }

        string property = polymorphism.TypeDiscriminatorPropertyName;
        if (!value.TryGetProperty(property, out JsonElement discriminator) || discriminator.ValueKind != JsonValueKind.String)
        {
            return typeInfo;
        }

        string? name = discriminator.GetString();
        foreach (JsonDerivedType derived in polymorphism.DerivedTypes)
        {
            if (derived.TypeDiscriminator is string named && named == name && FindTypeInfo(typeInfo.Options, derived.DerivedType) is { } shape)
            {
                return shape;
            }
        }

        return typeInfo;
    }

    /// <summary>The type info of the type, or of the value type a nullable one holds; null when the options know none.</summary>
    private static JsonTypeInfo? FindTypeInfo(JsonSerializerOptions options, Type? type)
    {
        if (type is null)
        {
            return null;
        }

        Type held = Nullable.GetUnderlyingType(type) ?? type;
        options.TryGetTypeInfo(held, out JsonTypeInfo? typeInfo);
        return typeInfo;
    }

    private static ContentFileAttribute? GetContentFile(JsonPropertyInfo property)
    {
        if (property.AttributeProvider is not { } provider)
        {
            return null;
        }

        object[] attributes = provider.GetCustomAttributes(typeof(ContentFileAttribute), inherit: true);
        if (attributes is [ContentFileAttribute attribute, ..])
        {
            return attribute;
        }

        return null;
    }
}
