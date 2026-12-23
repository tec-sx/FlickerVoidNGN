using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Bodies;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Wheels;

namespace Straylight.Framework.Physics.Tests.Wheels;

/// <summary>
/// A physics world with a wide ground (level or sloped) and cars on it: a hull of 1.6 by 1.15 by 3.7 m and 1,100 kg whose entity
/// stands on the ground between its wheels, and a two-wheeled one of 220 kg that leans.
/// </summary>
public sealed class WheeledTableTestsBuilder : IDisposable
{
    public const float CarMass = 1100;
    public const float Radius = 0.3f;

    public WheeledTableTestsBuilder()
    {
        World = new PhysicsManagerTestsBuilder();
    }

    public PhysicsManagerTestsBuilder World { get; }

    public PhysicsManager Physics
    {
        get
        {
            return World.Physics;
        }
    }

    public Entity Ground { get; private set; }

    /// <summary>A slope's turn: 0.2 rises 20 metres in 100, the way +Z.</summary>
    public static Quaternion Slope(float grade)
    {
        return Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.Atan(grade));
    }

    /// <summary>The table, over ground of friction 0.5 whose top goes through the origin.</summary>
    public WheeledTable Build(float grade = 0)
    {
        World.Build();
        Quaternion slope = Slope(grade);
        Vector3 down = Vector3.Transform(new Vector3(0, -1, 0), slope);
        Ground = World.Place(down, slope, Entity.None);
        ShapeHandle shape = Physics.Shapes.AddBox(new Vector3(1000, 1, 1000));
        Physics.AddBody(Ground, BodyDescription.Of(BodyKindType.Static, shape));
        return Physics.Wheels;
    }

    public static WheeledDescription CarDescription()
    {
        WheeledDescription description = WheeledDescription.Default;
        description.Torque = 190;
        description.TopSpeed = 25;
        description.AntiRoll = 5000;
        return description;
    }

    public static WheelDescription[] CarWheels()
    {
        WheelDescription[] wheels = new WheelDescription[4];
        for (int i = 0; i < 4; i++)
        {
            bool front = i < 2;
            WheelDescription wheel = new WheelDescription();
            wheel.Position = new Vector3(i % 2 == 0 ? 0.7f : -0.7f, Radius, front ? 1.2f : -1.2f);
            wheel.Radius = Radius;
            wheel.Width = 0.2f;
            wheel.Travel = 0.1f;
            wheel.Frequency = front ? 1.6f : 1.8f;
            wheel.Damping = 0.6f;
            wheel.SteerAngle = front ? float.DegreesToRadians(35) : 0;
            wheel.BrakeTorque = front ? 1400 : 800;
            wheel.HandBrakeTorque = front ? 0 : 2500;
            wheel.Inertia = 0.9f;
            wheel.Driven = front;
            wheels[i] = wheel;
        }

        return wheels;
    }

    public Entity Car(Vector3 position)
    {
        return Car(position, Quaternion.Identity, new Vector3(0, 0.5f, 0));
    }

    public Entity Car(Vector3 position, in WheeledDescription description)
    {
        return Car(position, Quaternion.Identity, new Vector3(0, 0.5f, 0), in description);
    }

    /// <summary>A car standing at the place, the middle of its mass at a point of its own space.</summary>
    public Entity Car(Vector3 position, Quaternion rotation, Vector3 centerOfMass)
    {
        return Car(position, rotation, centerOfMass, CarDescription());
    }

    private Entity Car(Vector3 position, Quaternion rotation, Vector3 centerOfMass, in WheeledDescription description)
    {
        Entity car = Hull(position, rotation, new Vector3(1.6f, 1.15f, 3.7f), 0.18f, CarMass, centerOfMass);
        Physics.Wheels.Add(car, in description, CarWheels());
        return car;
    }

    public Entity Motorcycle(Vector3 position)
    {
        Entity motorcycle = Hull(position, Quaternion.Identity, new Vector3(0.4f, 0.6f, 1), 0.25f, 220, new Vector3(0, 0.45f, 0));
        WheeledDescription description = WheeledDescription.Default;
        description.Torque = 38;
        description.IdleRpm = 1000;
        description.RedlineRpm = 9000;
        description.TopSpeed = 25;
        description.LeanAngle = float.DegreesToRadians(45);
        WheelDescription[] wheels = new WheelDescription[2];
        for (int i = 0; i < 2; i++)
        {
            bool front = i == 0;
            WheelDescription wheel = new WheelDescription();
            wheel.Position = new Vector3(0, 0.31f, front ? 0.725f : -0.725f);
            wheel.Radius = 0.31f;
            wheel.Width = 0.12f;
            wheel.Travel = 0.1f;
            wheel.Frequency = front ? 1.5f : 2;
            wheel.Damping = 0.5f;
            wheel.SteerAngle = front ? float.DegreesToRadians(30) : 0;
            wheel.Caster = front ? float.DegreesToRadians(30) : 0;
            wheel.BrakeTorque = front ? 500 : 250;
            wheel.HandBrakeTorque = front ? 0 : 600;
            wheel.Inertia = 0.5f;
            wheel.Driven = !front;
            wheels[i] = wheel;
        }

        Physics.Wheels.Add(motorcycle, description, wheels);
        return motorcycle;
    }

    /// <summary>A step of the world.</summary>
    public void Step()
    {
        World.Run(PhysicsManager.StepSeconds);
    }

    public void Run(float seconds)
    {
        World.Run(seconds);
    }

    /// <summary>Drives straight on until it goes this fast, and says how long it took; a minute at most.</summary>
    public float RunUpTo(Entity car, float speed)
    {
        int steps = 0;
        while (Physics.Wheels.GetSpeed(car) < speed && steps < 3600)
        {
            Physics.Wheels.SetInput(car, 1, 0, 0, 0);
            Step();
            steps++;
        }

        return steps * PhysicsManager.StepSeconds;
    }

    /// <summary>Brakes until it stands, and says how far it went; a minute at most.</summary>
    public float Stop(Entity car)
    {
        Vector3 from = Place(car);
        Physics.Wheels.SetInput(car, 0, 0, 1, 0);
        for (int i = 0; i < 3600 && Physics.Wheels.GetSpeed(car) > 0.05f; i++)
        {
            Step();
        }

        return Vector3.Distance(from, Place(car));
    }

    public Vector3 Place(Entity entity)
    {
        return World.Transforms.GetWorldPosition(entity);
    }

    /// <summary>How far its up leans from the world's, in degrees.</summary>
    public float Lean(Entity entity)
    {
        Vector3 up = Vector3.Transform(Vector3.UnitY, World.Transforms.GetWorldRotation(entity));
        return float.RadiansToDegrees(MathF.Acos(Math.Clamp(up.Y, -1, 1)));
    }

    public Vector3 Forward(Entity entity)
    {
        return Vector3.Transform(Vector3.UnitZ, World.Transforms.GetWorldRotation(entity));
    }

    public void Dispose()
    {
        World.Dispose();
    }

    // A box hull over the entity's place on the ground, the middle of its mass moved from the box's own to the point.
    private Entity Hull(Vector3 position, Quaternion rotation, Vector3 size, float clearance, float mass, Vector3 centerOfMass)
    {
        Entity hull = World.Place(position, rotation, Entity.None);
        Vector3 middle = new Vector3(0, clearance + size.Y / 2, 0);
        Transform place = Transform.Identity;
        place.Position = middle;
        ShapeHandle box = Physics.Shapes.AddBox(size / 2);
        ShapeHandle shape = Physics.Shapes.AddCompound(new ShapeHandle[] { box }, new Transform[] { place });
        BodyDescription description = BodyDescription.Of(BodyKindType.Dynamic, shape);
        description.Mass = mass;
        description.CenterOfMass = centerOfMass - middle;
        Physics.AddBody(hull, description);
        return hull;
    }
}
