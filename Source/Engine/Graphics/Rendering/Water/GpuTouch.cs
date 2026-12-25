using System;
using System.Numerics;
using System.Runtime.InteropServices;
using Straylight.Engine.Graphics.Scene;

namespace Straylight.Engine.Graphics.Rendering.Water;

/// <summary>A ball that touches the water or the plants as WaterSimulation.hlsl and Touch.hlsl read it, 32 bytes.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct GpuTouch
{
    public const int Size = 32;

    public Vector3 Position;
    public float Radius;
    public Vector3 Velocity;
    public float Padding;

    /// <summary>Those of the scene's touches on a square window of the world, as many as there is room for; the rows that are not whole are left out and counted.</summary>
    public static int Gather(TouchPoints touches, Vector2 windowMin, float windowSize, Span<GpuTouch> into, out int odd)
    {
        odd = 0;
        int count = 0;
        for (int row = 0; row < touches.Count && count < into.Length; row++)
        {
            if (!touches.IsWhole(row))
            {
                odd++;
                continue;
            }

            Vector3 position = touches.Position[row];
            float x = position.X - windowMin.X;
            float z = position.Z - windowMin.Y;
            if (x < 0 || z < 0 || x > windowSize || z > windowSize)
            {
                continue;
            }

            ref GpuTouch touch = ref into[count];
            touch.Position = position;
            touch.Radius = touches.Radius[row];
            touch.Velocity = touches.Velocity[row];
            count++;
        }

        return count;
    }
}
