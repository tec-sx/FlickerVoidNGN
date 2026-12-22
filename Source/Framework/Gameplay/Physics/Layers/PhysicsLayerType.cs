namespace Straylight.Framework.Gameplay.Physics.Layers;

/// <summary>
/// What a body is, for what collides with what. Static meets Moving, Character and Debris; Moving and Character meet Static,
/// Moving and Character, and areas notice them; Debris meets Static alone.
/// </summary>
public enum PhysicsLayerType : byte
{
    Static,
    Moving,
    Character,
    Debris,
}
