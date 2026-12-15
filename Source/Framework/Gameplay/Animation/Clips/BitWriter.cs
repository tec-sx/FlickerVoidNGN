using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Clips;

/// <summary>Packs values of any number of bits, up to 32, one after another, lowest bit first.</summary>
internal sealed class BitWriter
{
    private readonly List<byte> _bytes = new List<byte>();
    private ulong _pending;
    private int _pendingBits;

    public long Position { get; private set; }

    public void Write(uint value, int bits)
    {
        if (bits == 0)
        {
            return;
        }

        ulong masked = value & ((1UL << bits) - 1);
        _pending |= masked << _pendingBits;
        _pendingBits += bits;
        Position += bits;
        while (_pendingBits >= 8)
        {
            _bytes.Add((byte)_pending);
            _pending >>= 8;
            _pendingBits -= 8;
        }
    }

    /// <summary>The packed bytes, the last one filled with zeros, then 8 bytes of padding for readers that read whole words.</summary>
    public byte[] ToArray()
    {
        List<byte> bytes = new List<byte>(_bytes);
        if (_pendingBits > 0)
        {
            bytes.Add((byte)_pending);
        }

        bytes.AddRange(new byte[sizeof(ulong)]);
        return bytes.ToArray();
    }
}
