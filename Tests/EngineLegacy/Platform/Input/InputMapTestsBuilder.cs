using System.Text.Json.Nodes;

using FlickerVoid.EngineLegacy.Platform.Input;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Input;

/// <summary>Reads input maps written as JSON, as a game reads its data assets.</summary>
internal sealed class InputMapTestsBuilder : IDisposable
{
    private readonly Game _game = new(NullLoggerFactory.Instance);

    public InputMapTestsBuilder()
    {
        _game.AddInput();
    }

    public InputMap Build(string json)
    {
        JsonObject file = JsonNode.Parse(json)!.AsObject();
        return (InputMap)_game.Data.ReadAsset("Input.fvdata", file);
    }

    public void Dispose()
    {
        _game.Dispose();
    }
}
