using System;
using System.Buffers.Binary;
using System.IO;

using AwesomeAssertions;

using Straylight.Engine.Managers.Graphics.Pipelines;

namespace Straylight.Engine.Managers.Graphics.Tests.Pipelines;

public sealed class PipelineCacheFileTests
{
    private const uint Vendor = 0x10DE;
    private const uint Model = 0x2D04;

    [Fact]
    public void NamesTheFileByTheGpuAndItsDriversCacheId()
    {
        byte[] id = MakeId();

        string name = PipelineCacheFile.GetName(Vendor, Model, id);

        name.Should().Be("10DE-2D04-A0A1A2A3A4A5A6A7A8A9AAABACADAEAF.cache");
    }

    [Fact]
    public void KeepsTheCachesInTheUsersLocalData()
    {
        string folder = PipelineCacheFile.GetUserFolder();

        string expected = Path.Combine("Straylight", "Cache", "Pipelines");
        Path.IsPathRooted(folder).Should().BeTrue();
        folder.Should().EndWith(expected);
    }

    [Fact]
    public void TakesBytesThatBeginAsThisDriversCacheDoes()
    {
        byte[] id = MakeId();
        byte[] bytes = MakeCache(32, 1, Vendor, Model, id, 100);

        bool whole = PipelineCacheFile.IsFor(bytes, Vendor, Model, id);

        whole.Should().BeTrue();
    }

    [Theory]
    [InlineData(31, 1u, Vendor, Model, 0, "a header of another length")]
    [InlineData(32, 2u, Vendor, Model, 0, "a later header version")]
    [InlineData(32, 1u, 0x1002u, Model, 0, "another vendor's GPU")]
    [InlineData(32, 1u, Vendor, 0x2D05u, 0, "another model")]
    [InlineData(32, 1u, Vendor, Model, 1, "another driver's cache id")]
    public void RefusesBytesAnotherDriverWrote(int headerLength, uint version, uint vendor, uint model, int idChange, string because)
    {
        byte[] id = MakeId();
        byte[] written = MakeId();
        written[15] = (byte)(written[15] + idChange);
        byte[] bytes = MakeCache((uint)headerLength, version, vendor, model, written, 100);

        bool whole = PipelineCacheFile.IsFor(bytes, Vendor, Model, id);

        whole.Should().BeFalse(because);
    }

    [Fact]
    public void RefusesBytesCutOffInsideTheHeader()
    {
        byte[] id = MakeId();
        byte[] bytes = MakeCache(32, 1, Vendor, Model, id, 0);
        byte[] cut = bytes.AsSpan(0, 31).ToArray();

        PipelineCacheFile.IsFor(cut, Vendor, Model, id).Should().BeFalse();
        PipelineCacheFile.IsFor(Array.Empty<byte>(), Vendor, Model, id).Should().BeFalse();
        PipelineCacheFile.IsFor(bytes, Vendor, Model, id).Should().BeTrue("the header alone is an empty cache");
    }

    private static byte[] MakeId()
    {
        byte[] id = new byte[PipelineCacheFile.IdSize];
        for (int index = 0; index < id.Length; index++)
        {
            id[index] = (byte)(0xA0 + index);
        }

        return id;
    }

    private static byte[] MakeCache(uint headerLength, uint version, uint vendor, uint model, byte[] id, int more)
    {
        byte[] bytes = new byte[PipelineCacheFile.HeaderSize + more];
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(0), headerLength);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(4), version);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(8), vendor);
        BinaryPrimitives.WriteUInt32LittleEndian(bytes.AsSpan(12), model);
        id.CopyTo(bytes, 16);
        return bytes;
    }
}
