using FlickerVoid.EngineLegacy.Interaction;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EditorLegacy.Core.Tests.Scenes;

/// <summary>A project's game module that adds interaction, as a game's does, so its levels may hold interactables and use points.</summary>
internal sealed class TestInteractionModule : IGameModule
{
    public void Add(Game game) => game.AddInteraction();
}
