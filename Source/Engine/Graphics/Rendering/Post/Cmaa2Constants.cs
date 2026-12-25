using System.Runtime.InteropServices;

namespace Straylight.Engine.Graphics.Rendering.Post;

/// <summary>The push constants of Cmaa2.hlsl: the graded picture, the working buffer and where its lists lie in it.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct Cmaa2Constants
{
    public uint Source;
    public uint Work;
    public uint Width;
    public uint Height;

    /// <summary>The byte the candidates begin at.</summary>
    public uint Candidates;
    public uint CandidateLimit;

    /// <summary>The byte the blended colours begin at.</summary>
    public uint Items;
    public uint ItemLimit;
}
