using System;

namespace Straylight.Editor.Core.Paint;

/// <summary>What a stroke made of one brick of paint; a brick that wasn't there, or isn't any more, has no layers and no amounts.</summary>
public sealed class CoatBrickEdit
{
    public readonly uint Key;

    public ushort LayersBefore;
    public byte[] Before = Array.Empty<byte>();
    public ushort LayersAfter;
    public byte[] After = Array.Empty<byte>();

    public CoatBrickEdit(uint key)
    {
        Key = key;
    }
}
