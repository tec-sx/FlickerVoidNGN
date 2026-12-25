using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Fluids;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Framework.Physics.Tests.Fluids;

/// <summary>A physics world with boxes a metre across and half as high (a cube would float on its edge) in a fluid whose surface is level at height 0.</summary>
public sealed class FluidTableTestsBuilder : IDisposable
{
    public PhysicsManagerTestsBuilder World { get; } = new PhysicsManagerTestsBuilder();

    public PhysicsManager Physics
    {
        get
        {
            return World.Physics;
        }
    }

    public FluidTable Build()
    {
        World.Build();
        return Physics.Fluids;
    }

    public Entity Box(Vector3 position)
    {
        return World.Box(position, BodyKindType.Dynamic, new Vector3(0.5f, 0.25f, 0.5f), PhysicsLayerType.Moving, 100);
    }

    /// <summary>Lays the box in the fluid.</summary>
    public void Lay(Entity box, float buoyancy, Vector3 velocity)
    {
        Physics.Fluids.Set(box, Vector3.Zero, Vector3.UnitY, velocity, buoyancy, 0.5f, 0.05f);
    }

    /// <summary>Frames of the length given, whatever part of a step that is.</summary>
    public void Run(float seconds, float frameSeconds)
    {
        int frames = (int)MathF.Round(seconds / frameSeconds);
        for (int i = 0; i < frames; i++)
        {
            Physics.Step(frameSeconds);
            World.Transforms.UpdateWorld();
        }
    }

    public void Dispose()
    {
        World.Dispose();
    }
}
