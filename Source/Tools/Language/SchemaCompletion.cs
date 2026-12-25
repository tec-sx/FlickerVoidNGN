using System.Text.Json;

namespace Straylight.Tools.Language;

/// <summary>What can be written at a place of a text that was checked: the fields an object has not yet, or the values a field takes.</summary>
internal static class SchemaCompletion
{
    public static List<Suggestion> Find(JsonPiece root, string text, int place)
    {
        // A name begun without its quote is written over.
        int start = place;
        while (start > 0 && JsonText.IsOfWord(text[start - 1]))
        {
            start--;
        }

        List<Suggestion> found = new List<Suggestion>();
        Find(root, start, place, found);
        return found;
    }

    private static void Find(JsonPiece piece, int start, int place, List<Suggestion> found)
    {
        if (piece.Type == JsonPieceType.Object && IsWithin(piece, place))
        {
            FindInObject(piece, start, place, found);
        }
        else if (piece.Type == JsonPieceType.Array && IsWithin(piece, place))
        {
            FindInArray(piece, start, place, found);
        }
        else if (piece.Type == JsonPieceType.Missing || place < piece.Start)
        {
            AddValues(piece.Schemas, start, place, found);
        }
        else
        {
            AddValues(piece.Schemas, piece.Start, piece.End, found);
        }
    }

    private static void FindInObject(JsonPiece piece, int start, int place, List<Suggestion> found)
    {
        for (int i = 0; i < piece.Fields.Count; i++)
        {
            JsonField field = piece.Fields[i];
            if (place > field.Start && place <= field.End)
            {
                AddFields(piece, field, field.Start, field.End, found);
                return;
            }

            if (field.Colon >= 0 && place > field.Colon && place <= field.Value.End)
            {
                Find(field.Value, start, place, found);
                return;
            }
        }

        AddFields(piece, null, start, place, found);
    }

    private static void FindInArray(JsonPiece piece, int start, int place, List<Suggestion> found)
    {
        for (int i = 0; i < piece.Items.Count; i++)
        {
            JsonPiece item = piece.Items[i];
            if (place >= item.Start && place <= item.End)
            {
                Find(item, start, place, found);
                return;
            }
        }

        for (int i = 0; i < piece.Schemas.Count; i++)
        {
            JsonElement items;
            if (piece.Schemas[i].TryGet("items", out items))
            {
                List<Schema> described = new List<Schema>();
                described.Add(piece.Schemas[i].Over(items));
                AddValues(described, start, place, found);
            }
        }
    }

    private static bool IsWithin(JsonPiece piece, int place)
    {
        return place > piece.Start && (place < piece.End || (!piece.IsClosed && place == piece.End));
    }

    private static void AddFields(JsonPiece piece, JsonField? written, int start, int end, List<Suggestion> found)
    {
        for (int i = 0; i < piece.Schemas.Count; i++)
        {
            JsonElement properties;
            if (!piece.Schemas[i].TryGet("properties", out properties))
            {
                continue;
            }

            foreach (JsonProperty property in properties.EnumerateObject())
            {
                JsonField? taken = piece.Find(property.Name);
                if (taken is not null && taken != written)
                {
                    continue;
                }

                string text = JsonSerializer.Serialize(property.Name, SuggestionJson.Default.String);
                if (written is null || written.Colon < 0)
                {
                    text += ": ";
                }

                Schema described = piece.Schemas[i].Over(property.Value);
                Add(found, new Suggestion(start, end, text, GetHelp(described), true));
            }
        }
    }

    private static void AddValues(List<Schema> schemas, int start, int end, List<Suggestion> found)
    {
        for (int i = 0; i < schemas.Count; i++)
        {
            Schema schema = schemas[i];
            JsonElement word;
            if (schema.TryGet("$ref", out word))
            {
                Schema? named = schema.File.Find(word.GetString()!);
                if (named is null)
                {
                    continue;
                }

                schema = named.Value;
            }

            if (schema.TryGet("enum", out word))
            {
                foreach (JsonElement value in word.EnumerateArray())
                {
                    Add(found, new Suggestion(start, end, value.GetRawText(), string.Empty, false));
                }
            }

            if (schema.TryGet("const", out word))
            {
                Add(found, new Suggestion(start, end, word.GetRawText(), string.Empty, false));
            }

            if (schema.TryGet("type", out word) && word.ValueKind == JsonValueKind.String && word.ValueEquals("boolean"))
            {
                Add(found, new Suggestion(start, end, "true", GetHelp(schema), false));
                Add(found, new Suggestion(start, end, "false", GetHelp(schema), false));
            }
        }
    }

    /// <summary>The field whose name is at the place; null for none.</summary>
    public static JsonField? FindField(JsonPiece piece, int place)
    {
        for (int i = 0; i < piece.Fields.Count; i++)
        {
            JsonField field = piece.Fields[i];
            if (place >= field.Start && place <= field.End)
            {
                return field;
            }

            JsonField? inner = FindField(field.Value, place);
            if (inner is not null)
            {
                return inner;
            }
        }

        for (int i = 0; i < piece.Items.Count; i++)
        {
            JsonField? inner = FindField(piece.Items[i], place);
            if (inner is not null)
            {
                return inner;
            }
        }

        return null;
    }

    /// <summary>What the schema says of the value, with what it is when nobody writes it.</summary>
    public static string GetHelp(Schema schema)
    {
        string help = string.Empty;
        JsonElement word;
        if (schema.TryGet("description", out word))
        {
            help = word.GetString()!;
        }

        if (schema.TryGet("default", out word))
        {
            help = (help + " (" + word.GetRawText() + " when left out)").TrimStart();
        }

        return help;
    }

    private static void Add(List<Suggestion> found, Suggestion suggestion)
    {
        for (int i = 0; i < found.Count; i++)
        {
            if (found[i].Text == suggestion.Text)
            {
                return;
            }
        }

        found.Add(suggestion);
    }
}
