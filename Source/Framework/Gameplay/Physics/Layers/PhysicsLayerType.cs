namespace Straylight.Framework.Physics.Layers;

/// <summary>
/// What a body is, for what collides with what. Static meets everything else; Moving, Character and Loose meet each other too, and
/// areas notice them; Debris meets Static alone. Loose is for the many things that lie about: they are kept apart, so that those at
/// rest cost nothing while only people and machines move.
/// </summary>
public enum PhysicsLayerType : byte
{
    Static,
    Moving,
    Character,
    Debris,
    Loose,
}
