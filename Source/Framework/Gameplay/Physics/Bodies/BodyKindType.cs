namespace Straylight.Framework.Gameplay.Physics.Bodies;

/// <summary>How a body moves: never, where it is told, or as forces push it.</summary>
public enum BodyKindType : byte
{
    Static,
    Kinematic,
    Dynamic,
}
