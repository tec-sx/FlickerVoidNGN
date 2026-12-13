using FlickerVoid.EngineLegacy.Ai.Paths;
using FlickerVoid.EngineLegacy.Ai.Senses;
using FlickerVoid.EngineLegacy.Ai.Serialization;
using FlickerVoid.EngineLegacy.Characters.Movement;
using FlickerVoid.EngineLegacy.Physics;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Ai;

/// <summary>
/// Adds AI to a game: paths around obstacles (a fixed system following the obstacles that move), which characters then walk when added after <c>AddCharacters</c>, and the
/// <c>perception</c> and <c>perceivable</c> components with the system that lets perceivers see and hear (both services).
/// </summary>
public static class AiGameExtensions
{
    public static PathSystem AddAi(this Game game, NavigationSettings? settings = null)
    {
        game.Spawner.Register("perception", AiJsonContext.Default.Perception);
        game.Spawner.Register("perceivable", AiJsonContext.Default.Perceivable);
        PathSystem paths = new(game.World, game.Lifecycle, settings ?? new NavigationSettings());
        game.FixedSystems.Add(paths);
        game.Services.AddService(paths);
        CharacterMovementSystem? movement = game.Services.GetService<CharacterMovementSystem>();
        if (movement is not null)
        {
            movement.PathFinder = paths;
        }

        IPhysicsSystem? physics = game.Services.GetService<IPhysicsSystem>();
        PerceptionSystem perception = new(game.World, game.Events, game.Lifecycle, physics);
        game.FixedSystems.Add(perception);
        game.Services.AddService(perception);
        return paths;
    }
}
