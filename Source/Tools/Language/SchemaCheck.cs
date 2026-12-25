using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Straylight.Tools.Language;

/// <summary>
/// Checks a text's values by a schema, telling what is wrong, and leaves with each value the schemas that describe it, by which it is
/// completed. It knows the words of JSON Schema that the game's schemas use.
/// </summary>
internal static class SchemaCheck
{
    /// <summary>Whether the value is as the schema says; with no list to tell in, it leaves nothing behind.</summary>
    public static bool Check(JsonPiece piece, Schema schema, List<TextProblem>? problems)
    {
        JsonElement word;
        if (schema.TryGet("$ref", out word))
        {
            Schema? named = schema.File.Find(word.GetString()!);
            return named is null || Check(piece, named.Value, problems);
        }

        if (problems is not null)
        {
            piece.Schemas.Add(schema);
        }

        bool right = CheckValue(piece, schema, problems);
        right &= CheckChoices(piece, schema, problems);
        if (piece.Type == JsonPieceType.Object)
        {
            right &= CheckFields(piece, schema, problems);
        }
        else if (piece.Type == JsonPieceType.Array)
        {
            right &= CheckItems(piece, schema, problems);
        }

        return right;
    }

    private static bool CheckValue(JsonPiece piece, Schema schema, List<TextProblem>? problems)
    {
        if (piece.Type == JsonPieceType.Missing)
        {
            return true;
        }

        JsonElement word;
        if (schema.TryGet("type", out word) && !IsOfType(piece, word))
        {
            return Tell(piece, problems, "This should be " + DescribeType(word) + ".");
        }

        if (schema.TryGet("const", out word) && !Is(piece, word))
        {
            return Tell(piece, problems, "This should be " + word.GetRawText() + ".");
        }

        if (schema.TryGet("enum", out word) && !IsAny(piece, word))
        {
            return Tell(piece, problems, "'" + piece.Text + "' is none of the " + word.GetArrayLength().ToString(CultureInfo.InvariantCulture) + " names that can be here.");
        }

        if (piece.Type == JsonPieceType.Text && schema.TryGet("pattern", out word) && !Regex.IsMatch(piece.Text, word.GetString()!))
        {
            return Tell(piece, problems, "'" + piece.Text + "' does not fit: it should match " + word.GetString() + ".");
        }

        if (piece.Type == JsonPieceType.Number)
        {
            double number = double.Parse(piece.Text, CultureInfo.InvariantCulture);
            if (schema.TryGet("minimum", out word) && number < word.GetDouble())
            {
                return Tell(piece, problems, "This should be " + word.GetRawText() + " or more.");
            }

            if (schema.TryGet("maximum", out word) && number > word.GetDouble())
            {
                return Tell(piece, problems, "This should be " + word.GetRawText() + " or less.");
            }
        }

        return true;
    }

    /// <summary>The schemas that a schema joins (<c>allOf</c>), picks from (<c>anyOf</c>) or asks for in some cases (<c>if</c>).</summary>
    private static bool CheckChoices(JsonPiece piece, Schema schema, List<TextProblem>? problems)
    {
        bool right = true;
        JsonElement word;
        if (schema.TryGet("allOf", out word))
        {
            foreach (JsonElement part in word.EnumerateArray())
            {
                right &= Check(piece, schema.Over(part), problems);
            }
        }

        JsonElement then;
        if (schema.TryGet("if", out word) && schema.TryGet("then", out then) && Check(piece, schema.Over(word), null))
        {
            right &= Check(piece, schema.Over(then), problems);
        }

        if (!schema.TryGet("anyOf", out word))
        {
            return right;
        }

        foreach (JsonElement choice in word.EnumerateArray())
        {
            Schema picked = schema.Over(choice);
            if (Check(piece, picked, null))
            {
                return Check(piece, picked, problems) && right;
            }
        }

        return Tell(piece, problems, "This is none of the kinds of value that can be here.");
    }

    private static bool CheckFields(JsonPiece piece, Schema schema, List<TextProblem>? problems)
    {
        bool right = true;
        JsonElement properties;
        bool hasProperties = schema.TryGet("properties", out properties);
        JsonElement others;
        bool hasOthers = schema.TryGet("additionalProperties", out others);
        for (int i = 0; i < piece.Fields.Count; i++)
        {
            JsonField field = piece.Fields[i];
            JsonElement rule;
            if (hasProperties && properties.TryGetProperty(field.Name, out rule))
            {
                right &= Check(field.Value, schema.Over(rule), problems);
            }
            else if (!hasOthers || IsNote(field.Name, schema))
            {
                continue;
            }
            else if (others.ValueKind == JsonValueKind.False)
            {
                problems?.Add(new TextProblem(field.Start, field.End, "There is no field '" + field.Name + "' here."));
                right = false;
            }
            else
            {
                right &= Check(field.Value, schema.Over(others), problems);
            }
        }

        JsonElement required;
        if (!schema.TryGet("required", out required))
        {
            return right;
        }

        foreach (JsonElement name in required.EnumerateArray())
        {
            if (piece.Find(name.GetString()!) is null)
            {
                problems?.Add(new TextProblem(piece.Start, piece.Start + 1, "The field '" + name.GetString() + "' is missing."));
                right = false;
            }
        }

        return right;
    }

    private static bool CheckItems(JsonPiece piece, Schema schema, List<TextProblem>? problems)
    {
        bool right = true;
        JsonElement word;
        if (schema.TryGet("items", out word))
        {
            for (int i = 0; i < piece.Items.Count; i++)
            {
                right &= Check(piece.Items[i], schema.Over(word), problems);
            }
        }

        if (schema.TryGet("minItems", out word) && piece.Items.Count < word.GetInt32())
        {
            return Tell(piece, problems, "This should have " + word.GetRawText() + " values or more.");
        }

        if (schema.TryGet("maxItems", out word) && piece.Items.Count > word.GetInt32())
        {
            return Tell(piece, problems, "This should have " + word.GetRawText() + " values or fewer.");
        }

        return right;
    }

    private static bool IsNote(string name, Schema schema)
    {
        JsonElement patterns;
        if (!schema.TryGet("patternProperties", out patterns))
        {
            return false;
        }

        foreach (JsonProperty pattern in patterns.EnumerateObject())
        {
            if (Regex.IsMatch(name, pattern.Name))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOfType(JsonPiece piece, JsonElement type)
    {
        if (type.ValueKind != JsonValueKind.Array)
        {
            return IsOfType(piece, type.GetString()!);
        }

        foreach (JsonElement choice in type.EnumerateArray())
        {
            if (IsOfType(piece, choice.GetString()!))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsOfType(JsonPiece piece, string type)
    {
        switch (piece.Type)
        {
            case JsonPieceType.Object:
                return type == "object";
            case JsonPieceType.Array:
                return type == "array";
            case JsonPieceType.Text:
                return type == "string";
            case JsonPieceType.Number:
                return type == "number" || (type == "integer" && double.IsInteger(double.Parse(piece.Text, CultureInfo.InvariantCulture)));
            case JsonPieceType.Null:
                return type == "null";
            default:
                return type == "boolean";
        }
    }

    private static string DescribeType(JsonElement type)
    {
        if (type.ValueKind != JsonValueKind.Array)
        {
            return DescribeType(type.GetString()!);
        }

        List<string> names = new List<string>();
        foreach (JsonElement choice in type.EnumerateArray())
        {
            names.Add(DescribeType(choice.GetString()!));
        }

        return string.Join(" or ", names);
    }

    private static string DescribeType(string type)
    {
        switch (type)
        {
            case "string":
                return "a text";
            case "integer":
                return "a whole number";
            case "number":
                return "a number";
            case "boolean":
                return "true or false";
            case "array":
                return "a list";
            case "object":
                return "an object";
            default:
                return type;
        }
    }

    private static bool IsAny(JsonPiece piece, JsonElement values)
    {
        foreach (JsonElement value in values.EnumerateArray())
        {
            if (Is(piece, value))
            {
                return true;
            }
        }

        return false;
    }

    private static bool Is(JsonPiece piece, JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.String)
        {
            return piece.Type == JsonPieceType.Text && value.ValueEquals(piece.Text);
        }

        return piece.Type != JsonPieceType.Text && value.GetRawText() == piece.Text;
    }

    private static bool Tell(JsonPiece piece, List<TextProblem>? problems, string message)
    {
        problems?.Add(new TextProblem(piece.Start, piece.End, message));
        return false;
    }
}
