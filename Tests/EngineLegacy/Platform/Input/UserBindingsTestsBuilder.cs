using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Input;

/// <summary>
/// Builds the player's bindings over a project's input map written as JSON, for input actions over a fake keyboard and mouse, with
/// the player's file in a temporary folder.
/// </summary>
internal sealed class UserBindingsTestsBuilder : IDisposable
{
    public const string ProjectMap = """
        {
          "type": "inputMap",
          "actions": [
            {
              "id": "Input.Move",
              "bindings": [
                { "key": "W", "value": [0, 1] }, { "key": "S", "value": [0, -1] },
                { "key": "A", "value": [-1, 0] }, { "key": "D", "value": [1, 0] }
              ]
            },
            { "id": "Input.Use", "bindings": [ { "button": "Left" } ] },
            { "id": "Input.ScanMode", "bindings": [ { "key": "F" } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Move", "Input.Use", "Input.ScanMode" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private readonly Game _game = new(NullLoggerFactory.Instance);
    private readonly string _folder = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));

    public UserBindingsTestsBuilder()
    {
        _game.AddInput();
        Actions = new InputActions(Input, _game.Events, new InputMap());
        Directory.CreateDirectory(_folder);
    }

    public InputState Input { get; } = new();

    public InputActions Actions { get; }

    /// <summary>The player's bindings file.</summary>
    public string PlayerFile => Path.Combine(_folder, UserBindings.FileName);

    public InputMap Project { get; private set; } = new();

    /// <summary>The player's bindings, loaded over the project's map.</summary>
    public UserBindings Build()
    {
        UserBindings bindings = BuildUnloaded();
        Problems = bindings.Load(Project);
        return bindings;
    }

    /// <summary>The player's bindings for the project's map, not read yet.</summary>
    public UserBindings BuildUnloaded()
    {
        Project = Read(ProjectMap);
        return new UserBindings(Actions, _game.Data, PlayerFile);
    }

    /// <summary>What the last <see cref="Build"/> skipped and why.</summary>
    public IReadOnlyList<string> Problems { get; private set; } = [];

    public UserBindingsTestsBuilder WithPlayerFile(string json)
    {
        File.WriteAllText(PlayerFile, json);
        return this;
    }

    /// <summary>The input map the player's file holds.</summary>
    public InputMap ReadPlayerFile()
    {
        string json = File.ReadAllText(PlayerFile);
        return Read(json);
    }

    public void Dispose()
    {
        _game.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    private InputMap Read(string json)
    {
        JsonObject file = JsonNode.Parse(json)!.AsObject();
        return (InputMap)_game.Data.ReadAsset("Input.fvdata", file);
    }
}
