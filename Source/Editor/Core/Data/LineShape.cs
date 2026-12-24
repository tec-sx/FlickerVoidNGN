using System.Globalization;
using System.Text.Json.Serialization.Metadata;

using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Data;

/// <summary>
/// A list whose items each give another definition a number, found by its shape as the editor knows no kit: a modifier's lines, an
/// ability's costs, a sheet's values. Each item has a reference, a <c>value</c> and maybe what is done with it: added, multiplied, set.
/// </summary>
internal sealed class LineShape
{
    private const string AmountProperty = "value";
    private const string Plus = "+";
    private const string Product = "×";

    private readonly INamedValues _names;

    private LineShape(JsonPropertyInfo list, JsonTypeInfo item, JsonPropertyInfo named, JsonPropertyInfo amount, JsonPropertyInfo? action, INamedValues names)
    {
        List = list;
        Item = item;
        Named = named;
        Amount = amount;
        Action = action;
        _names = names;
    }

    public JsonPropertyInfo List { get; }

    public JsonTypeInfo Item { get; }

    /// <summary>The item's reference to what it gives the number to.</summary>
    public JsonPropertyInfo Named { get; }

    public JsonPropertyInfo Amount { get; }

    /// <summary>What the item does with the number, one of an enum's; null where there is but one way.</summary>
    public JsonPropertyInfo? Action { get; }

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
            LineShape? shape = Read(list, item);
            if (shape is not null)
            {
                return shape;
            }
        }

        return null;
    }

    /// <summary>The shape of a list with such items; null for items of another.</summary>
    public static LineShape? Read(JsonPropertyInfo list, JsonTypeInfo item)
    {
        if (item.Kind != JsonTypeInfoKind.Object || item.CreateObject is null)
        {
            return null;
        }

        JsonPropertyInfo? named = null;
        JsonPropertyInfo? amount = null;
        JsonPropertyInfo? action = null;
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
            else if (action is null && property.PropertyType.IsEnum)
            {
                action = property;
            }
        }

        if (named is null || amount is null)
        {
            return null;
        }

        JsonTypeInfo reference = item.Options.GetTypeInfo(named.PropertyType);
        INamedValues? names = reference.Converter as INamedValues;
        if (names is null)
        {
            return null;
        }

        return new LineShape(list, item, named, amount, action, names);
    }

    /// <summary>What an item gives its number to; none while that is not chosen.</summary>
    public Tag GetId(object item)
    {
        DefinitionReference? named = Named.Get!(item) as DefinitionReference;
        if (named is null)
        {
            return Tag.None;
        }

        return named.Id;
    }

    public string GetTitle(Tag id)
    {
        return _names.GetTitle(id);
    }

    /// <summary>The ids of all that an item may name.</summary>
    public List<string> FindNames()
    {
        List<string> names = new List<string>();
        _names.AddNames(names);
        return names;
    }

    /// <summary>What an item does with its number, as a sign; empty where there is but one way.</summary>
    public string GetSign(object item)
    {
        if (Action is null)
        {
            return string.Empty;
        }

        object done = Action.Get!(item)!;
        string action = done.ToString()!;
        if (action == "Add")
        {
            return Plus;
        }

        if (action == "Times")
        {
            return Product;
        }

        if (action == "Set")
        {
            return "=";
        }

        return action;
    }

    /// <summary>What an item says in short, such as "Strength +2" or "Strength ×1.5"; empty while it names nothing.</summary>
    public string Write(object item)
    {
        Tag id = GetId(item);
        if (id.IsNone)
        {
            return string.Empty;
        }

        string title = GetTitle(id);
        string sign = GetSign(item);
        float amount = (float)Amount.Get!(item)!;
        string number = amount.ToString("0.###", CultureInfo.InvariantCulture);
        if (sign == Plus && amount < 0)
        {
            sign = string.Empty;
        }
        else if (sign.Length > 0 && sign != Plus && sign != Product)
        {
            sign += " ";
        }

        return title + " " + sign + number;
    }
}
