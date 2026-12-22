using System;
using System.Buffers.Binary;
using System.IO;
using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace Straylight.Engine.Managers.Graphics.Scene;

/// <summary>
/// A volume's grid of irradiance probes: each probe's light, and how far it sees in each direction, which keeps its light from
/// passing through walls. Baked by <see cref="Rendering.IrradianceBaker"/> and kept in a <c>.slprobes</c> file, or traced live by
/// the renderer, which hold the same data. A baked grid is read and written through the Resource Manager
/// (<c>Resources.Load&lt;IrradianceProbes&gt;</c>, <c>Resources.Save</c>).
/// </summary>
public sealed class IrradianceProbes
{
    /// <summary>The width and height of each probe's octahedral map of distances.</summary>
    public const int DistanceSize = 16;

    /// <summary>The most probes a file's volume has along an axis; a file that counts more is damaged.</summary>
    public const int MaxCount = 1024;

    /// <summary>The most probes of one volume, about 70 MB of them.</summary>
    public const int MostProbes = 32768;

    private const int DistanceTexels = DistanceSize * DistanceSize;

    // "FVPR".
    private const uint Magic = 0x52505646;
    private const uint Version = 2;

    public readonly int CountX;
    public readonly int CountY;
    public readonly int CountZ;

    /// <summary>Every probe, x changing fastest, then y, then z.</summary>
    public readonly IrradianceProbe[] Probes;

    /// <summary>
    /// Each probe's octahedral map of how far it sees, in the probes' order, <see cref="DistanceSize"/> rows of texels each (folded
    /// as the G-buffer folds normals): the mean distance and the mean squared distance of the texel's directions, as shares of the
    /// probe's reach, 1.5 times the diagonal of the cells between probes; 1 where nothing lies within it.
    /// </summary>
    public readonly Vector2[] Distances;

    /// <summary>Creates dark probes that see nothing within their reach.</summary>
    public IrradianceProbes(int countX, int countY, int countZ)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(countX, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(countY, 1);
        ArgumentOutOfRangeException.ThrowIfLessThan(countZ, 1);
        if (!Holds(countX, countY, countZ))
        {
            throw new ArgumentOutOfRangeException(nameof(countX), "A probe volume holds at most " + MostProbes + " probes.");
        }

        CountX = countX;
        CountY = countY;
        CountZ = countZ;
        int count = countX * countY * countZ;
        Probes = new IrradianceProbe[count];
        Distances = new Vector2[count * DistanceTexels];
        Array.Fill(Distances, Vector2.One);
    }

    /// <summary>How many bytes <see cref="WriteTo"/> writes: every probe's light, then every probe's distances.</summary>
    public int ByteCount
    {
        get { return GetByteCount(CountX, CountY, CountZ); }
    }

    /// <summary>How many bytes a grid of that many probes holds, as the GPU reads it.</summary>
    public static int GetByteCount(int countX, int countY, int countZ)
    {
        int count = countX * countY * countZ;
        return (count * Unsafe.SizeOf<IrradianceProbe>()) + (count * DistanceTexels * Unsafe.SizeOf<Vector2>());
    }

    /// <summary>Whether a volume can hold that many probes each way: at least one, and no more than <see cref="MostProbes"/> in all.</summary>
    public static bool Holds(int countX, int countY, int countZ)
    {
        bool counted = countX >= 1 && countY >= 1 && countZ >= 1 && countX <= MaxCount && countY <= MaxCount && countZ <= MaxCount;
        return counted && (long)countX * countY * countZ <= MostProbes;
    }

    public int GetIndex(int x, int y, int z)
    {
        return (((z * CountY) + y) * CountX) + x;
    }

    /// <summary>Copies every probe's light, then every probe's distances, as the GPU reads them.</summary>
    public void WriteTo(Span<byte> destination)
    {
        ReadOnlySpan<IrradianceProbe> probes = Probes;
        ReadOnlySpan<Vector2> distances = Distances;
        ReadOnlySpan<byte> light = MemoryMarshal.AsBytes(probes);
        ReadOnlySpan<byte> seen = MemoryMarshal.AsBytes(distances);
        light.CopyTo(destination);
        Span<byte> after = destination.Slice(light.Length);
        seen.CopyTo(after);
    }

    /// <summary>Takes every probe's light, then every probe's distances, as <see cref="WriteTo"/> lays them out.</summary>
    public void ReadFrom(ReadOnlySpan<byte> source)
    {
        Span<IrradianceProbe> probes = Probes;
        Span<Vector2> distances = Distances;
        Span<byte> light = MemoryMarshal.AsBytes(probes);
        Span<byte> seen = MemoryMarshal.AsBytes(distances);
        ReadOnlySpan<byte> lightBytes = source.Slice(0, light.Length);
        lightBytes.CopyTo(light);
        ReadOnlySpan<byte> seenBytes = source.Slice(light.Length, seen.Length);
        seenBytes.CopyTo(seen);
    }

    /// <summary>Writes the <c>.slprobes</c> file: a magic number, the version, the three counts, then the bytes of <see cref="WriteTo"/>.</summary>
    internal void Save(Stream stream)
    {
        byte[] bytes = new byte[20 + ByteCount];
        Span<byte> header = new Span<byte>(bytes, 0, 20);
        BinaryPrimitives.WriteUInt32LittleEndian(header, Magic);
        BinaryPrimitives.WriteUInt32LittleEndian(header.Slice(4), Version);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(8), CountX);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(12), CountY);
        BinaryPrimitives.WriteInt32LittleEndian(header.Slice(16), CountZ);
        Span<byte> body = new Span<byte>(bytes, 20, ByteCount);
        WriteTo(body);
        stream.Write(bytes, 0, bytes.Length);
    }

    /// <summary>Reads a <c>.slprobes</c> file's bytes, as <see cref="Save"/> wrote them.</summary>
    internal static IrradianceProbes Load(ReadOnlySpan<byte> file)
    {
        if (file.Length < 20 || BinaryPrimitives.ReadUInt32LittleEndian(file) != Magic)
        {
            throw new InvalidDataException("The file isn't an irradiance probes file.");
        }

        uint version = BinaryPrimitives.ReadUInt32LittleEndian(file.Slice(4));
        if (version != Version)
        {
            throw new InvalidDataException("The probes file is version " + version + ", which knows nothing of the probes' distances; bake it again.");
        }

        int countX = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(8));
        int countY = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(12));
        int countZ = BinaryPrimitives.ReadInt32LittleEndian(file.Slice(16));
        if (countX < 1 || countX > MaxCount || countY < 1 || countY > MaxCount || countZ < 1 || countZ > MaxCount)
        {
            throw new InvalidDataException("The probes file counts " + countX + " by " + countY + " by " + countZ + " probes; a volume has 1 to " + MaxCount + " each way.");
        }

        long count = (long)countX * countY * countZ;
        long byteCount = (count * Unsafe.SizeOf<IrradianceProbe>()) + (count * DistanceTexels * Unsafe.SizeOf<Vector2>());
        if (file.Length - 20 < byteCount)
        {
            throw new InvalidDataException("The probes file ends before its probes do.");
        }

        IrradianceProbes probes = new IrradianceProbes(countX, countY, countZ);

        ReadOnlySpan<byte> body = file.Slice(20, probes.ByteCount);
        probes.ReadFrom(body);
        return probes;
    }
}
