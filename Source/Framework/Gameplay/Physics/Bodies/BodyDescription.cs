using System.Numerics;
using Straylight.Framework.Physics.Layers;
using Straylight.Framework.Physics.Shapes;

namespace Straylight.Framework.Physics.Bodies;

/// <summary>What a body is made with. A mass of 0 takes the shape's at the density of water.</summary>
public struct BodyDescription
{
    public BodyKindType Kind;
    public ShapeHandle Shape;
    public float Mass;
    public float Friction;
    public float Restitution;

    /// <summary>How far the middle of a dynamic body's mass is moved from the shape's own, in the body's space.</summary>
    public Vector3 CenterOfMass;

    /// <summary>The share of its velocity a dynamic body loses in a second with nothing touching it.</summary>
    public float LinearDamping;

    /// <summary>The same of its turning.</summary>
    public float AngularDamping;

    public PhysicsLayerType Layer;

    /// <summary>Paths go round it.</summary>
    public bool IsObstacle;

    /// <summary>A dynamic body lies where it is put, asleep, until something touches or wakes it.</summary>
    public bool StartsAsleep;

    /// <summary>Another table makes, keeps and writes the body, such as a solid's: the rigidBody kind neither writes nor removes it.</summary>
    public bool IsOwned;

    /// <summary>A body of the kind on its usual layer: statics on Static, the rest on Moving, with a friction of 0.5 and dampings of 0.05.</summary>
    public static BodyDescription Of(BodyKindType kind, ShapeHandle shape)
    {
        BodyDescription description = new BodyDescription();
        description.Kind = kind;
        description.Shape = shape;
        description.Friction = 0.5f;
        description.LinearDamping = 0.05f;
        description.AngularDamping = 0.05f;
        description.Layer = PhysicsLayerType.Moving;
        if (kind == BodyKindType.Static)
        {
            description.Layer = PhysicsLayerType.Static;
            description.IsObstacle = true;
        }

        return description;
    }
}
