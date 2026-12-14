using System;
using System.Text.Json;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Rules;

/// <summary>Reading the pieces rules share from their JSON.</summary>
internal static class RuleReading
{
    public static Tag ReadTag(JsonElement data, string name, TagRegistry tags)
    {
        if (data.TryGetProperty(name, out JsonElement value))
        {
            string? tag = value.GetString();
            if (!string.IsNullOrEmpty(tag))
            {
                return tags.Get(tag);
            }
        }

        return Tag.None;
    }

    public static RuleSubjectType ReadSubject(JsonElement data)
    {
        if (data.TryGetProperty("on", out JsonElement value) && string.Equals(value.GetString(), "instigator", StringComparison.OrdinalIgnoreCase))
        {
            return RuleSubjectType.Instigator;
        }

        return RuleSubjectType.Target;
    }

    public static CompareType ReadCompare(JsonElement data)
    {
        if (!data.TryGetProperty("compare", out JsonElement value))
        {
            return CompareType.Equal;
        }

        string? text = value.GetString();
        switch (text)
        {
            case "notEqual":
                return CompareType.NotEqual;
            case "less":
                return CompareType.Less;
            case "lessOrEqual":
                return CompareType.LessOrEqual;
            case "greater":
                return CompareType.Greater;
            case "greaterOrEqual":
                return CompareType.GreaterOrEqual;
            default:
                return CompareType.Equal;
        }
    }

    public static LocalizedText ReadText(JsonElement data, string name)
    {
        if (data.TryGetProperty(name, out JsonElement value))
        {
            return LocalizedText.Read(value);
        }

        return LocalizedText.Empty;
    }
}
