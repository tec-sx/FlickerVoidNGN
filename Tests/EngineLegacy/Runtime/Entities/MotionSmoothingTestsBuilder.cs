using System.Numerics;

using Arch.Core;
using Arch.System;

using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Entities;
using FlickerVoid.EngineLegacy.Runtime.Loop;

using Microsoft.Extensions.Logging.Abstractions;

namespace FlickerVoid.EngineLegacy.Runtime.Tests.Entities;

/// <summary>
/// Builds a game whose one fixed system walks the mover a metre along X each step, noting where each step found it, as characters
/// and bodies move in fixed steps; the mover is drawn between steps unless it is nested.
/// </summary>
internal sealed class MotionSmoothingTestsBuilder : IDisposable
{
    private readonly Walker _walker;

    public MotionSmoothingTestsBuilder()
    {
        Game = new Game(NullLoggerFactory.Instance);
        _walker = new Walker(Game.World);
        Game.FixedSystems.Add(_walker);
        Mover = Game.World.Create(new Transform(), new SmoothedMotion());
        _walker.Mover = Mover;
    }

    public Game Game { get; }

    public Entity Mover { get; }

    /// <summary>Where each fixed step found the mover before moving it.</summary>
    public IReadOnlyList<float> Found => _walker.Found;

    public TimeSpan Step => Game.Loop.FixedStep;

    public float ShownX => Game.World.Get<Transform>(Mover).Position.X;

    public MotionSmoothingTestsBuilder Nested()
    {
        Entity parent = Game.World.Create(new Transform());
        Game.World.Add(Mover, new NestedUnder(parent));
        return this;
    }

    /// <summary>Takes the mover out from under its parent and puts it somewhere, as getting out of a car does.</summary>
    public void Unnested(Vector3 position)
    {
        Game.World.Remove<NestedUnder>(Mover);
        Place(position);
    }

    public void Tick(double steps)
    {
        TimeSpan elapsed = Step * steps;
        Game.Tick(elapsed);
    }

    public void Place(Vector3 position) => Game.World.Set(Mover, new Transform { Position = position });

    public void Dispose() => Game.Dispose();

    private sealed class Walker(World world) : BaseSystem<World, GameTime>(world)
    {
        public Entity Mover { get; set; }

        public List<float> Found { get; } = [];

        public override void Update(in GameTime t)
        {
            ref Transform transform = ref World.Get<Transform>(Mover);
            Found.Add(transform.Position.X);
            transform.Position += Vector3.UnitX;
        }
    }
}
