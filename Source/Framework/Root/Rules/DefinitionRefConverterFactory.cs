using System;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Straylight.Framework.Rules;

/// <summary>Gives the converter of a <see cref="DefinitionRef{T}"/> of every declared kind, made as the kind was declared (no reflection).</summary>
public sealed class DefinitionRefConverterFactory : JsonConverterFactory
{
    private readonly RuleTypes _rules;

    public DefinitionRefConverterFactory(RuleTypes rules)
    {
        _rules = rules;
    }

    public override bool CanConvert(Type typeToConvert)
    {
        DefinitionLibrary? library = _rules.Definitions;
        return library is not null && library.FindReferenceConverter(typeToConvert, _rules.Tags) is not null;
    }

    public override JsonConverter? CreateConverter(Type typeToConvert, JsonSerializerOptions options)
    {
        DefinitionLibrary? library = _rules.Definitions;
        if (library is null)
        {
            return null;
        }

        return library.FindReferenceConverter(typeToConvert, _rules.Tags);
    }
}
