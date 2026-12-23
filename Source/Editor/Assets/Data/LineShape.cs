using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Assets.Data;

/// <summary>
/// The list of a kind whose items each give another definition a number, found by its shape as the editor knows no kit: a modifier's
/// lines, an ability's costs, a sheet's values. Each item has a reference and a <c>value</c>.
/// </summary>
internal sealed class LineShape
{
    private const string AmountProperty = "value";

    private LineShape(JsonPropertyInfo list, JsonTypeInfo item, JsonPropertyInfo named, JsonPropertyInfo amount)
    {
        List = list;
        Item = item;
        Named = named;
        Amount = amount;
    }

    public JsonPropertyInfo List { get; }

    public JsonTypeInfo Item { get; }

    /// <summary>The item's reference to what it gives the number to.</summary>
    public JsonPropertyInfo Named { get; }

    public JsonPropertyInfo Amount { get; }

    /// <summary>The kind's first list of that shape; null for a kind with none.</summary>
    public static LineShape? Find(JsonTypeInfo kind)
    {
        foreach (JsonPropertyInfo list in kind.Properties)
        {
            JsonTypeInfo type = kind.Options.GetTypeInfo(list.PropertyType);
            if (list.Get is null || list.Set is null || type.Kind != JsonTypeInfoKind.Enumerable || type.ElementType is null || type.ElementType.IsValueType)
            {
                continue;
            }

            JsonTypeInfo item = kind.Options.GetTypeInfo(type.ElementType);
            if (item.Kind != JsonTypeInfoKind.Object || item.CreateObject is null)
            {
                continue;
            }

            JsonPropertyInfo? named = null;
            JsonPropertyInfo? amount = null;
            foreach (JsonPropertyInfo property in item.Properties)
            {
                if (named is null && typeof(DefinitionReference).IsAssignableFrom(property.PropertyType))
                {
                    named = property;
                }
                else if (property.PropertyType == typeof(float) && string.Equals(property.Name, AmountProperty, StringComparison.Ordinal))
                {
                    amount = property;
                }
            }

            if (named is not null && amount is not null)
            {
                return new LineShape(list, item, named, amount);
            }
        }

        return null;
    }
}
