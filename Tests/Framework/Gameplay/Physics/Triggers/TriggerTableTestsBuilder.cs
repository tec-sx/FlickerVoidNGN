using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Physics.Bodies;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;
using Straylight.Framework.Gameplay.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Physics.Tests.Triggers;

/// <summary>A physics world with a floor and areas of two kinds, keepers that walk as kinematic capsules and crates that fall.</summary>
public sealed class TriggerTableTestsBuilder : IDisposable
{
    public TriggerTableTestsBuilder()
    {
        World = new PhysicsManagerTestsBuilder();
        Area = World.Tags.Declare("Area");
        Music = World.Tags.Declare("Area.Music");
        Camera = World.Tags.Declare("Area.Cue.Camera");
        Keeper = World.Tags.Declare("Role.Keeper");
    }

    public PhysicsManagerTestsBuilder World { get; }

    public Tag Area { get; }

    public Tag Music { get; }

    public Tag Camera { get; }

    public Tag Keeper { get; }

    public TriggerTable Triggers
    {
        get
        {
            return World.Physics.Triggers;
        }
    }

    public TriggerTable Build()
    {
        World.Build();
        World.Floor();
        return World.Physics.Triggers;
    }

    public Entity AddArea(Vector3 position, Vector3 halfSize, Tag kind, Tag activatedBy)
    {
        Entity area = World.Place(position);
        ShapeHandle shape = World.Physics.Shapes.AddBox(halfSize);
        Triggers.Add(area, shape, kind, activatedBy);
        return area;
    }

    /// <summary>A kinematic capsule on the Character layer carrying the keeper's role, standing on the floor.</summary>
    public Entity AddKeeper(Vector3 feet)
    {
        Entity keeper = World.Place(feet + new Vector3(0, 0.9f, 0));
        ShapeHandle shape = World.Physics.Shapes.AddCapsule(0.3f, 1.8f);
        BodyDescription description = BodyDescription.Of(BodyKindType.Kinematic, shape);
        description.Layer = PhysicsLayerType.Character;
        World.Physics.AddBody(keeper, description);
        World.EntityTags.Grant(keeper, Keeper);
        return keeper;
    }

    public Entity AddCrate(Vector3 position)
    {
        return World.Box(position, BodyKindType.Dynamic);
    }

    /// <summary>Walks the keeper along the floor to the point at the speed a second, a step at a time, hearing the areas as it goes.</summary>
    public void Walk(Entity keeper, Vector3 to, float speed, List<TriggerEvent> entered, List<TriggerEvent> left)
    {
        Vector3 from = World.Transforms.GetWorldPosition(keeper);
        to.Y = from.Y;
        float length = Vector3.Distance(from, to);
        int steps = (int)MathF.Ceiling(length / (speed * PhysicsManager.StepSeconds));
        for (int i = 1; i <= steps; i++)
        {
            Vector3 at = Vector3.Lerp(from, to, (float)i / steps);
            World.Physics.MoveKinematic(keeper, at, Quaternion.Identity);
            Step(entered, left);
        }
    }

    /// <summary>Frames of one step each for the seconds given, hearing the areas.</summary>
    public void Run(float seconds, List<TriggerEvent> entered, List<TriggerEvent> left)
    {
        int frames = (int)MathF.Round(seconds / PhysicsManager.StepSeconds);
        for (int i = 0; i < frames; i++)
        {
            Step(entered, left);
        }
    }

    public void Dispose()
    {
        World.Dispose();
    }

    private void Step(List<TriggerEvent> entered, List<TriggerEvent> left)
    {
        World.Physics.Step(PhysicsManager.StepSeconds);
        World.Transforms.UpdateWorld();
        entered.AddRange(Triggers.Entered.ToArray());
        left.AddRange(Triggers.Left.ToArray());
    }
}
