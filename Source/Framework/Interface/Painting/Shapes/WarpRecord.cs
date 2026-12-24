using System.Numerics;
using System.Runtime.InteropServices;

namespace Straylight.Framework.Painting.Shapes;

/// <summary>What moves the pixels of the shapes in it from their place, as the GPU reads it (Paint.hlsl).</summary>
[StructLayout(LayoutKind.Sequential, Pack = 4)]
internal struct WarpRecord
{
    public const int Size = 48;

    /// <summary>A ripple's middle, a glitch's corner, on the target.</summary>
    public Vector2 Middle;

    /// <summary>How far it moves a pixel at most.</summary>
    public float Push;

    /// <summary>How far a glitch parts the colours; how far a ripple runs, 0 for a glitch.</summary>
    public float Split;
    public float Reach;

    /// <summary>How high a slice is, or how long a wave.</summary>
    public float Length;

    /// <summary>When a ripple began, and how fast it runs.</summary>
    public float Start;
    public float Speed;

    /// <summary>How far this one and those around it move a pixel at most.</summary>
    public float Room;
    public uint Color;

    /// <summary>The first clip that stays where it is, as it lies around this one and those around it, plus one, or 0.</summary>
    public uint Clip;

    /// <summary>The one around this one plus one, or 0.</summary>
    public uint Next;
}
