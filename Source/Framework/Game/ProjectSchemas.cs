using System;
using System.IO;
using System.Text.Json.Nodes;
using Straylight.Engine.Graphics;
using Straylight.Engine.Graphics.Rendering;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework.Input;
using Straylight.Framework.Rules;

namespace Straylight.Framework;

/// <summary>
/// The JSON schemas by which an IDE checks and completes a project's files, for <c>--schemas</c>: one for each kind of definition and
/// one that picks among them by a <c>.sldata</c> file's <c>"type"</c>, and those of the files in the project's Config folder, with the
/// game's CVars, keys and tags. Which file goes by which is told to the IDE, as VS Code's settings file does.
/// </summary>
internal static class ProjectSchemas
{
    private const string Folder = ".schemas";
    private const string Extension = ".schema.json";

    private const string Choice = """{ "if": { "required": [ "type" ], "properties": { "type": {} } }, "then": {} }""";

    private const string Project = """
        {
          "type": "object",
          "additionalProperties": false,
          "patternProperties": { "^\\$": {} },
          "properties": {
            "name": { "type": "string", "description": "The game's name; none given takes the file's." },
            "version": { "type": "string" },
            "startScene": { "type": "string", "pattern": "\\.slscene$", "description": "The scene the game starts in and the editor opens, a path in Content." },
            "splash": { "type": "string", "description": "The picture the editor shows while the project builds, relative to this file." }
          }
        }
        """;

    private const string Tags = """
        {
          "type": "object",
          "additionalProperties": false,
          "patternProperties": { "^\\$": {} },
          "properties": {
            "tags": { "type": "array", "uniqueItems": true, "items": { "type": "string", "pattern": "^[^.]+(\\.[^.]+)*$" } }
          }
        }
        """;

    private const string Input = """
        {
          "type": "object",
          "additionalProperties": false,
          "patternProperties": { "^\\$": {} },
          "properties": {
            "actions": { "type": "array", "items": { "$ref": "#/definitions/action" } },
            "contexts": { "type": "array", "items": { "$ref": "#/definitions/context" } },
            "world": { "$ref": "#/definitions/tag", "description": "The context read outside every other; none reads every action." }
          },
          "definitions": {
            "action": {
              "type": "object",
              "required": [ "id" ],
              "additionalProperties": false,
              "properties": {
                "id": { "$ref": "#/definitions/tag" },
                "hold": { "type": "number", "minimum": 0, "description": "The seconds it is held before it counts." },
                "bindings": { "type": "array", "items": { "$ref": "#/definitions/binding" } }
              }
            },
            "binding": {
              "type": "object",
              "additionalProperties": false,
              "properties": {
                                "mouseMovement": { "type": "boolean" },
                "scroll": { "type": "boolean" },
                "value": { "type": "array", "items": { "type": "number" }, "minItems": 2, "maxItems": 2, "description": "What it adds to the action, such as [0, 1] for up." },
                "travel": { "type": "number", "description": "How far an axis or a stick goes before it counts as down; half when left out." }
              }
            },
            "context": {
              "type": "object",
              "required": [ "id" ],
              "additionalProperties": false,
              "properties": {
                "id": { "$ref": "#/definitions/tag" },
                "actions": { "type": "array", "items": { "$ref": "#/definitions/tag" } }
              }
            }
          }
        }
        """;

    /// <summary>Writes them into <c>.schemas</c> of the project's folder, over those there.</summary>
    public static void Write(Game game, string projectFolder)
    {
        string folder = Path.Combine(projectFolder, Folder);
        Directory.CreateDirectory(folder);
        JsonArray choices = new JsonArray();
        JsonArray types = new JsonArray();
        foreach (string kind in game.Definitions.KindNames)
        {
            JsonObject schema = game.Definitions.CreateSchema(kind, game.Tags);
            Write(folder, kind, schema);
            types.Add((JsonNode)kind);
            JsonNode choice = JsonNode.Parse(Choice)!;
            choice["if"]!["properties"]!["type"]!["const"] = kind;
            choice["then"]!["$ref"] = kind + Extension;
            choices.Add(choice);
        }

        JsonNode data = JsonNode.Parse("""{ "type": "object", "required": [ "type" ], "properties": { "type": {} } }""")!;
        data["properties"]!["type"]!["enum"] = types;
        data["allOf"] = choices;
        Write(folder, "data", data);

        JsonNode project = JsonNode.Parse(Project)!;
        Write(folder, "project", project);
        JsonNode tags = JsonNode.Parse(Tags)!;
        Write(folder, "tags", tags);
        JsonNode input = CreateInput(game.Tags);
        Write(folder, "input", input);
        JsonNode settings = CreateSettings(game);
        Write(folder, "settings", settings);
    }

    private static JsonNode CreateInput(TagRegistry tags)
    {
        JsonNode input = JsonNode.Parse(Input)!;
        JsonNode lists = input["definitions"]!;
        lists["tag"] = List(tags.Names);
        JsonNode binding = lists["binding"]!["properties"]!;
        binding["key"] = ListInputs(BindingKindType.Key);
        binding["button"] = ListInputs(BindingKindType.MouseButton);
        binding["gamepad"] = ListInputs(BindingKindType.GamepadButton);
        binding["axis"] = ListInputs(BindingKindType.GamepadAxis);
        binding["stick"] = ListInputs(BindingKindType.GamepadStick);
        return input;
    }

    private static JsonObject ListInputs(BindingKindType kind)
    {
        ReadOnlySpan<string?> names = InputNames.GetNames(kind);
        return List(names);
    }

    /// <summary>A text that is one of the names, those left empty aside.</summary>
    private static JsonObject List(ReadOnlySpan<string?> names)
    {
        JsonArray choices = new JsonArray();
        for (int i = 0; i < names.Length; i++)
        {
            string? name = names[i];
            if (!string.IsNullOrEmpty(name))
            {
                choices.Add((JsonNode)name);
            }
        }

        JsonObject list = new JsonObject();
        list["type"] = "string";
        list["enum"] = choices;
        return list;
    }

    // A game with no window has not declared what the renderer's and the window's owners would.
    private static JsonObject CreateSettings(Game game)
    {
        ConfigurationManager configuration = game.Engine.Configuration;
        if (game.Engine.Graphics is null)
        {
            GraphicsOptions options = new GraphicsOptions();
            GraphicsSettings graphics = new GraphicsSettings(options.VSync);
            graphics.Register(configuration);
            WindowOptions opened = new WindowOptions();
            WindowSettings window = new WindowSettings(opened.Mode, opened.Size);
            window.Register(configuration);
        }

        return configuration.CreateSchema();
    }

    private static void Write(string folder, string name, JsonNode schema)
    {
        string path = Path.Combine(folder, name + Extension);
        File.WriteAllText(path, schema.ToJsonString());
    }
}
