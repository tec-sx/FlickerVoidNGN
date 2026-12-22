using System;
using System.IO;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public sealed class BuiltReaderTests
{
    [Fact]
    public void ReadsWhatABinaryWriterWrote()
    {
        using MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);
        writer.Write(0x1234u);
        writer.Write(2);
        writer.Write("Hero");
        writer.Write(true);
        writer.Write(3);
        writer.Write(1f);
        writer.Write(2f);
        writer.Write(3f);
        stream.Position = 0;
        using BuiltReader reader = new BuiltReader(stream);

        reader.ReadHeader(0x1234u, 2, "rig");
        reader.ReadText().Should().Be("Hero");
        reader.ReadBool().Should().BeTrue();
        reader.ReadNumbers<float>().Should().Equal(1, 2, 3);
        stream.Position.Should().Be(stream.Length);
    }

    [Fact]
    public void SaysWhichVersionAnOlderFileIs()
    {
        using MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);
        writer.Write(0x1234u);
        writer.Write(1);
        stream.Position = 0;
        using BuiltReader reader = new BuiltReader(stream);

        Action read = () => reader.ReadHeader(0x1234u, 2, "rig");

        read.Should().Throw<InvalidDataException>().WithMessage("*version 1*version 2*");
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    [InlineData(4)]
    public void RefusesALengthTheFileDoesNotHoldBeforeItMakesTheList(int length)
    {
        using MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);
        writer.Write(length);
        writer.Write(1f);
        writer.Write(1f);
        writer.Write(1f);
        stream.Position = 0;
        using BuiltReader reader = new BuiltReader(stream);
        long before = GC.GetAllocatedBytesForCurrentThread();

        Action read = () => reader.ReadNumbers<float>();

        read.Should().Throw<InvalidDataException>();
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        made.Should().BeLessThan(1_000_000);
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(1e30f)]
    public void RefusesANumberThatIsNone(float number)
    {
        using MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);
        writer.Write(number);
        stream.Position = 0;
        using BuiltReader reader = new BuiltReader(stream);

        Action read = () => reader.ReadNumber();

        read.Should().Throw<InvalidDataException>();
    }
}
