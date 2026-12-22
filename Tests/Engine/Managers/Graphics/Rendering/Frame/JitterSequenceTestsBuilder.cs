using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Frame;


namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Frame;

/// <summary>Builds a jitter sequence and takes its offsets in turn.</summary>
internal sealed class JitterSequenceTestsBuilder
{
    private readonly JitterSequence _sequence = new JitterSequence();

    /// <summary>The next offsets of a sequence of that many phases.</summary>
    public Vector2[] Take(int count, int phases)
    {
        Vector2[] offsets = new Vector2[count];
        for (int index = 0; index < count; index++)
        {
            offsets[index] = _sequence.Next(phases);
        }

        return offsets;
    }
}
