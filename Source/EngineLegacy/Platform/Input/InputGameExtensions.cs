using FlickerVoid.EngineLegacy.Platform.Serialization;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Platform.Input;

/// <summary>Adds input to a game: input maps as data assets (<c>inputMap</c>), and with a window's input, the <see cref="InputActions"/> system.</summary>
public static class InputGameExtensions
{
    /// <summary>
    /// Registers the input map type, so the editor can create and edit maps, and declares the keys' names; a game also reads maps
    /// with <see cref="AddInputActions"/>.
    /// </summary>
    public static void AddInput(this Game game)
    {
        game.Data.AddResolver(PlatformJsonContext.Default);
        game.Data.Register<InputMap>("inputMap");
        game.Localization.Declare(KeyNames.All);
    }

    /// <summary>Reads input actions from <paramref name="input"/> each frame, before the game's frame systems, with an empty map until one is set.</summary>
    public static InputActions AddInputActions(this Game game, IInputState input)
    {
        InputActions actions = new(input, game.Events, new InputMap()) { Facts = game.Facts };
        game.FrameSystems.Add(actions);
        game.Services.AddService(actions);
        return actions;
    }
}
