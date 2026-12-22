using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Joints;
using Straylight.Framework.Gameplay.Physics.Layers;

namespace Straylight.Framework.Gameplay.Physics.Tests.Joints;

/// <summary>A physics world with a floor, a door to hang on a hinge and a platform to lift on a slider.</summary>
public sealed class JointTableTestsBuilder : IDisposable
{
    public JointTableTestsBuilder()
    {
        World = new PhysicsManagerTestsBuilder();
    }

    public PhysicsManagerTestsBuilder World { get; }

    public JointTable Joints
    {
        get
        {
            return World.Physics.Joints;
        }
    }

    public JointTable Build()
    {
        World.Build();
        World.Floor();
        return World.Physics.Joints;
    }

    /// <summary>A door leaf 1 m wide and 2 m tall standing on the floor, its hinge side at x = 0.</summary>
    public Entity AddDoor()
    {
        return World.Box(new Vector3(0.5f, 1.05f, 0), BodyKindType.Dynamic, new Vector3(0.5f, 1, 0.05f), PhysicsLayerType.Moving, 40);
    }

    /// <summary>A hinge up the door's left edge that turns a quarter either way.</summary>
    public static HingeDescription DoorHinge()
    {
        HingeDescription hinge = new HingeDescription();
        hinge.Point = new Vector3(-0.5f, 0, 0);
        hinge.Axis = Vector3.UnitY;
        hinge.Min = -MathF.PI / 2;
        hinge.Max = MathF.PI / 2;
        return hinge;
    }

    /// <summary>A platform 2 m square, 0.2 m thick, a metre over the floor.</summary>
    public Entity AddPlatform()
    {
        return World.Box(new Vector3(0, 1, 0), BodyKindType.Dynamic, new Vector3(1, 0.1f, 1), PhysicsLayerType.Moving, 200);
    }

    /// <summary>A slider straight up that goes 3 m up from where it was made and none down.</summary>
    public static SliderDescription Lift()
    {
        SliderDescription slider = new SliderDescription();
        slider.Axis = Vector3.UnitY;
        slider.Min = 0;
        slider.Max = 3;
        return slider;
    }

    public void Run(float seconds)
    {
        World.Run(seconds);
    }

    public void Dispose()
    {
        World.Dispose();
    }
}
