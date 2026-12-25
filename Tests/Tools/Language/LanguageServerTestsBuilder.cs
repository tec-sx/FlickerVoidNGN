using System.Text.Json.Nodes;

namespace Straylight.Tools.Language.Tests;

/// <summary>A project's folder with the schemas its game wrote, and a server spoken to as an IDE does.</summary>
public sealed class LanguageServerTestsBuilder : IDisposable
{
    private readonly string _project = Directory.CreateTempSubdirectory("straylight-language-").FullName;
    private readonly List<JsonObject> _asked = new List<JsonObject>();
    private int _count;

    public LanguageServerTestsBuilder()
    {
        WithSchema("data", """
            {
              "type": "object",
              "required": [ "type" ],
              "properties": { "type": { "enum": [ "item", "recipe" ] } },
              "allOf": [
                { "if": { "required": [ "type" ], "properties": { "type": { "const": "item" } } }, "then": { "$ref": "item.schema.json" } }
              ]
            }
            """);
        WithSchema("item", """
            {
              "type": [ "object", "null" ],
              "properties": {
                "type": { "const": "item" },
                "id": { "$ref": "#/definitions/tag" },
                "weight": { "type": "number", "minimum": 0, "maximum": 100, "description": "In kilograms.", "default": 1 },
                "count": { "type": "integer" },
                "consumed": { "type": "boolean" },
                "icon": { "type": [ "string", "null" ], "pattern": "(\\.png)$" },
                "holds": { "type": "array", "items": { "$ref": "#/definitions/tag" } }
              },
              "patternProperties": { "^\\$": {} },
              "additionalProperties": false,
              "definitions": { "tag": { "type": "string", "enum": [ "Item.Ale", "Item.Key" ] } }
            }
            """);
    }

    public void Dispose()
    {
        Directory.Delete(_project, true);
    }

    public LanguageServerTestsBuilder WithSchema(string kind, string schema)
    {
        string folder = Path.Combine(_project, ".schemas");
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, kind + ".schema.json"), schema);
        return this;
    }

    /// <summary>What the server finds wrong in a file with this text: the words marked, and what it says of them.</summary>
    public List<string> FindProblems(string file, string text)
    {
        Open(file, text);
        JsonNode told = Run().Single(message => (string?)message["method"] == "textDocument/publishDiagnostics");
        List<string> problems = new List<string>();
        foreach (JsonNode? problem in told["params"]!["diagnostics"]!.AsArray())
        {
            problems.Add(Cut(text, problem!["range"]!) + ": " + (string)problem["message"]!);
        }

        return problems;
    }

    /// <summary>The text after each suggestion for the place of the bar in it was taken, the bar at its end.</summary>
    public List<string> Complete(string file, string text)
    {
        JsonNode? result = Ask("textDocument/completion", file, text);
        string bare = text.Replace("|", string.Empty);
        List<string> taken = new List<string>();
        foreach (JsonNode? item in result!.AsArray())
        {
            JsonNode edit = item!["textEdit"]!;
            int start = GetPlace(bare, edit["range"]!["start"]!);
            int end = GetPlace(bare, edit["range"]!["end"]!);
            taken.Add(string.Concat(bare.AsSpan(0, start), (string)edit["newText"]!, "|", bare.AsSpan(end)));
        }

        return taken;
    }

    public JsonNode? Ask(string method, string file, string text)
    {
        int place = text.IndexOf('|');
        Open(file, text.Remove(place, 1));
        JsonObject parameters = new JsonObject
        {
            ["textDocument"] = new JsonObject { ["uri"] = GetUri(file) },
            ["position"] = new JsonObject { ["line"] = text.AsSpan(0, place).Count('\n'), ["character"] = place - text.LastIndexOf('\n', place) - 1 },
        };
        _count++;
        _asked.Add(new JsonObject { ["id"] = _count, ["method"] = method, ["params"] = parameters });
        return Run().Single(message => message["id"] is not null)["result"];
    }

    public LanguageServerTestsBuilder Say(JsonObject message)
    {
        _asked.Add(message);
        return this;
    }

    /// <summary>All the server said to what was said until now.</summary>
    public List<JsonNode> Run()
    {
        using MemoryStream input = new MemoryStream();
        MessageStream writer = new MessageStream(Stream.Null, input);
        foreach (JsonObject message in _asked)
        {
            writer.Write(message);
        }

        _asked.Clear();
        input.Position = 0;
        using MemoryStream output = new MemoryStream();
        new LanguageServer(new MessageStream(input, output)).Run();
        output.Position = 0;
        MessageStream reader = new MessageStream(output, Stream.Null);
        List<JsonNode> said = new List<JsonNode>();
        while (reader.Read() is JsonNode message)
        {
            said.Add(message);
        }

        return said;
    }

    private void Open(string file, string text)
    {
        JsonObject document = new JsonObject { ["uri"] = GetUri(file), ["text"] = text };
        _asked.Add(new JsonObject { ["method"] = "textDocument/didOpen", ["params"] = new JsonObject { ["textDocument"] = document } });
    }

    private string GetUri(string file)
    {
        return new Uri(Path.Combine(_project, file)).AbsoluteUri;
    }

    private static string Cut(string text, JsonNode range)
    {
        int start = GetPlace(text, range["start"]!);
        int end = GetPlace(text, range["end"]!);
        return text.Substring(start, end - start);
    }

    private static int GetPlace(string text, JsonNode position)
    {
        int place = 0;
        for (int line = (int)position["line"]!; line > 0; line--)
        {
            place = text.IndexOf('\n', place) + 1;
        }

        return place + (int)position["character"]!;
    }
}
