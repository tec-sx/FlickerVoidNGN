namespace Straylight.Kits.Handling;

/// <summary>What people can lift, pull and throw; the game's own numbers go here.</summary>
public sealed class HandlingSetup
{
    /// <summary>Kilograms that are carried, and metres of its longest side; what is more is dragged.</summary>
    public float CarryMass = 25;
    public float CarrySize = 0.8f;

    /// <summary>Kilograms that are dragged at most.</summary>
    public float DragMass = 150;

    /// <summary>In newtons.</summary>
    public float Strength = 600;

    /// <summary>In metres a second for one kilogram; a heavier thing leaves slower. And metres it is thrown at most.</summary>
    public float ThrowSpeed = 9;
    public float ThrowRange = 12;

    /// <summary>The share of their speed people keep under the most they can carry or drag; less weight slows them less.</summary>
    public float HeavyStep = 0.5f;

    /// <summary>In metres: how far a hand reaches from the body's middle line.</summary>
    public float Reach = 1.6f;

    /// <summary>The numbers of the body's animation graph that are 1 while it carries or drags.</summary>
    public string CarryParameter = "Carrying";
    public string DragParameter = "Dragging";
}
