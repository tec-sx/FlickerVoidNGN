using System;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>
/// Up to <see cref="Clip.SegmentFrames"/> frames of a compressed clip: the bits each animated track takes per value, each
/// component's range inside the clip's range in 8 bits, and where each frame's values start in the clip's data.
/// </summary>
public sealed class ClipSegment
{
    public int StartFrame;

    public int FrameCount;

    /// <summary>Bits per component of each animated track: 0 when the segment holds it still, 32 for a float kept whole.</summary>
    public byte[] Bits = Array.Empty<byte>();

    /// <summary>For each animated track's three components, the segment's lowest value and its extent, in 255ths of the clip's range.</summary>
    public byte[] Ranges = Array.Empty<byte>();

    /// <summary>Where each animated track starts within a frame, in bits.</summary>
    public int[] TrackOffsets = Array.Empty<int>();

    /// <summary>The bits one frame of the segment takes.</summary>
    public int FrameBits;

    /// <summary>Where the segment's first frame starts in the clip's data, in bits.</summary>
    public long DataOffset;
}
