using Arch.Core;

using FlickerVoid.Engine.Characters.Movement;
using FlickerVoid.Engine.Characters.Serialization;
using FlickerVoid.Engine.Physics;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Entities;
using FlickerVoid.Engine.Runtime.Loop;

namespace FlickerVoid.Engine.Characters;

/// <summary>
/// Adds point and click characters to a game: the <c>characterMover</c> component and the movement system (a service, whose path finder
/// a paths module sets), after physics when the game has it, with every mover drawn between its steps and taking the root motion
/// its animations hand it; saves keep where saveable characters walk and turn.
/// </summary>
public static class CharacterGameExtensions
{
    public static CharacterMovementSystem AddCharacters(this Game game)
    {
        game.Spawner.Register("characterMover", CharactersJsonContext.Default.CharacterMover);
        game.SaveStates.AddComponent("destination", CharactersJsonContext.Default.Destination);
        game.SaveStates.AddComponent("facing", CharactersJsonContext.Default.Facing);
        IPhysicsSystem? physics = game.Services.GetService<IPhysicsSystem>();
        CharacterMovementSystem movement = new(game.World, game.Events, physics);
        game.FixedSystems.Add(movement);
        game.Services.AddService(movement);
        World world = game.World;
        game.Lifecycle.OnAttach((Entity entity, ref CharacterMover _) => Attach(world, entity));
        game.Lifecycle.OnActivate((Entity entity, ref CharacterMover _) => MotionSmoothing.Smooth(world, entity));
        return movement;
    }

    /// <summary>Lets animations hand the mover their root motion.</summary>
    private static void Attach(World world, Entity entity)
    {
        if (!world.Has<RootMotionHandover>(entity))
        {
            world.Add(entity, new RootMotionHandover());
        }
    }
}
