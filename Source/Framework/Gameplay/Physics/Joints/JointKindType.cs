namespace Straylight.Framework.Physics.Joints;

/// <summary>How a joint lets its body move: turning about an axis, sliding along one, or turning every way about a point.</summary>
public enum JointKindType : byte
{
    Hinge,
    Slider,
    Ball,
}
