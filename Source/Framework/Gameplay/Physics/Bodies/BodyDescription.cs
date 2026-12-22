using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Gameplay.Physics.Shapes;

namespace Straylight.Framework.Gameplay.Physics.Bodies;

/// <summary>What a body is made with. A mass of 0 takes the shape's at the density of water.</summary>
public struct BodyDescription
{
    public BodyKindType Kind;
    public ShapeHandle Shape;
    public float Mass;
    public float Friction;
    public float Restitution;
    public PhysicsLayerType Layer;

    /// <summary>Paths go round it.</summary>
    public bool IsObstacle;

    /// <summary>Another table makes, keeps and writes the body, such as a solid's: the rigidBody kind neither writes nor removes it.</summary>
    public bool IsOwned;

    /// <summary>A body of the kind on its usual layer: statics on Static, the rest on Moving, with a friction of 0.5.</summary>
    public static BodyDescription Of(BodyKindType kind, ShapeHandle shape)
    {
        BodyDescription description = new BodyDescription();
        description.Kind = kind;
        description.Shape = shape;
        description.Friction = 0.5f;
        description.Layer = PhysicsLayerType.Moving;
        if (kind == BodyKindType.Static)
        {
            description.Layer = PhysicsLayerType.Static;
            description.IsObstacle = true;
        }

        return description;
    }
}
