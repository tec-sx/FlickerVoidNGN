using System.Text.Json.Nodes;

namespace Straylight.Tools.Language;

/// <summary>
/// Answers an IDE about the project's files, by the Language Server Protocol: what is wrong in them as they are written, what can be
/// written at a place, and what a field means.
/// </summary>
internal sealed class LanguageServer
{
    private const int NoSuchMethod = -32601;
    private const int ErrorSeverity = 1;
    private const int FieldKind = 5;
    private const int ValueKind = 12;

    private readonly MessageStream _messages;
    private readonly Dictionary<string, OpenText> _texts = new Dictionary<string, OpenText>(StringComparer.Ordinal);
    private readonly Dictionary<string, SchemaFolder> _schemas = new Dictionary<string, SchemaFolder>(StringComparer.Ordinal);

    public LanguageServer(MessageStream messages)
    {
        _messages = messages;
    }

    /// <summary>Answers until the IDE says goodbye or is gone.</summary>
    public void Run()
    {
        JsonNode? message = _messages.Read();
        while (message is not null)
        {
            string method = (string?)message["method"] ?? string.Empty;
            if (method == "exit")
            {
                return;
            }

            JsonNode? id = message["id"];
            JsonNode? parameters = message["params"];
            if (id is null)
            {
                Follow(method, parameters);
            }
            else
            {
                Answer(id, method, parameters);
            }

            message = _messages.Read();
        }
    }

    private void Follow(string method, JsonNode? parameters)
    {
        JsonNode? document = parameters?["textDocument"];
        if (document is null)
        {
            return;
        }

        string uri = (string)document["uri"]!;
        switch (method)
        {
            case "textDocument/didOpen":
                Show(uri, (string)document["text"]!);
                break;
            case "textDocument/didChange":
                // The whole text comes with every change, as Initialize asks for.
                JsonArray changes = parameters!["contentChanges"]!.AsArray();
                Show(uri, (string)changes[changes.Count - 1]!["text"]!);
                break;
            case "textDocument/didClose":
                _texts.Remove(uri);
                Tell(uri, new JsonArray());
                break;
        }
    }

    private void Answer(JsonNode id, string method, JsonNode? parameters)
    {
        JsonObject answer = new JsonObject();
        answer["id"] = id.DeepClone();
        switch (method)
        {
            case "initialize":
                answer["result"] = Initialize();
                break;
            case "shutdown":
                answer["result"] = null;
                break;
            case "textDocument/completion":
                answer["result"] = Complete(parameters!);
                break;
            case "textDocument/hover":
                answer["result"] = Explain(parameters!);
                break;
            default:
                JsonObject error = new JsonObject();
                error["code"] = NoSuchMethod;
                error["message"] = method + " is not answered.";
                answer["error"] = error;
                break;
        }

        _messages.Write(answer);
    }

    private static JsonNode Initialize()
    {
        return JsonNode.Parse("""
            {
              "serverInfo": { "name": "Straylight" },
              "capabilities": {
                "textDocumentSync": { "openClose": true, "change": 1 },
                "completionProvider": { "triggerCharacters": [ "\"", ":" ] },
                "hoverProvider": true
              }
            }
            """)!;
    }

    private void Show(string uri, string text)
    {
        OpenText read = OpenText.Read(text, FindSchema(uri));
        _texts[uri] = read;
        JsonArray problems = new JsonArray();
        for (int i = 0; i < read.Problems.Count; i++)
        {
            TextProblem problem = read.Problems[i];
            JsonObject told = new JsonObject();
            told["range"] = MakeRange(read.Lines, problem.Start, problem.End);
            told["severity"] = ErrorSeverity;
            told["source"] = "Straylight";
            told["message"] = problem.Message;
            problems.Add((JsonNode)told);
        }

        Tell(uri, problems);
    }

    private void Tell(string uri, JsonArray problems)
    {
        JsonObject parameters = new JsonObject();
        parameters["uri"] = uri;
        parameters["diagnostics"] = problems;
        JsonObject message = new JsonObject();
        message["method"] = "textDocument/publishDiagnostics";
        message["params"] = parameters;
        _messages.Write(message);
    }

    private JsonNode Complete(JsonNode parameters)
    {
        JsonArray items = new JsonArray();
        OpenText? text;
        if (!_texts.TryGetValue((string)parameters["textDocument"]!["uri"]!, out text))
        {
            return items;
        }

        int place = GetPlace(text.Lines, parameters);
        List<Suggestion> suggestions = SchemaCompletion.Find(text.Root, text.Text, place);
        for (int i = 0; i < suggestions.Count; i++)
        {
            Suggestion suggestion = suggestions[i];
            JsonObject edit = new JsonObject();
            edit["range"] = MakeRange(text.Lines, suggestion.Start, suggestion.End);
            edit["newText"] = suggestion.Text;
            JsonObject item = new JsonObject();
            item["label"] = suggestion.Text.TrimEnd(' ', ':').Trim('"');
            item["kind"] = suggestion.IsField ? FieldKind : ValueKind;
            item["documentation"] = suggestion.Help;
            item["filterText"] = suggestion.Text;
            item["textEdit"] = edit;
            items.Add((JsonNode)item);
        }

        return items;
    }

    private JsonNode? Explain(JsonNode parameters)
    {
        OpenText? text;
        if (!_texts.TryGetValue((string)parameters["textDocument"]!["uri"]!, out text))
        {
            return null;
        }

        int place = GetPlace(text.Lines, parameters);
        JsonField? field = SchemaCompletion.FindField(text.Root, place);
        string help = string.Empty;
        for (int i = 0; field is not null && help.Length == 0 && i < field.Value.Schemas.Count; i++)
        {
            help = SchemaCompletion.GetHelp(field.Value.Schemas[i]);
        }

        if (help.Length == 0)
        {
            return null;
        }

        JsonObject contents = new JsonObject();
        contents["kind"] = "plaintext";
        contents["value"] = help;
        JsonObject hover = new JsonObject();
        hover["contents"] = contents;
        hover["range"] = MakeRange(text.Lines, field!.Start, field.End);
        return hover;
    }

    private Schema? FindSchema(string uri)
    {
        string path = new Uri(uri).LocalPath;
        string? folder = SchemaFolder.FindAbove(path);
        if (folder is null)
        {
            return null;
        }

        SchemaFolder? schemas;
        if (!_schemas.TryGetValue(folder, out schemas))
        {
            schemas = new SchemaFolder(folder);
            _schemas.Add(folder, schemas);
        }

        return schemas.FindFor(path);
    }

    private static int GetPlace(TextLines lines, JsonNode parameters)
    {
        JsonNode position = parameters["position"]!;
        return lines.GetPlace((int)position["line"]!, (int)position["character"]!);
    }

    private static JsonObject MakeRange(TextLines lines, int start, int end)
    {
        JsonObject range = new JsonObject();
        range["start"] = MakePosition(lines, start);
        range["end"] = MakePosition(lines, end);
        return range;
    }

    private static JsonObject MakePosition(TextLines lines, int place)
    {
        int line = lines.FindLine(place);
        JsonObject position = new JsonObject();
        position["line"] = line;
        position["character"] = place - lines.GetStart(line);
        return position;
    }
}
