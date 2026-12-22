using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public sealed class BuiltReaderTests
{
    [Fact]
    public void ReadsWhatABinaryWriterWrote()
    {
        string letters = new string('é', 300);
        byte[] file = Write(writer =>
        {
            writer.Write(0x1234u);
            writer.Write(2);
            writer.Write("Hero");
            writer.Write(letters);
            writer.Write(true);
            writer.Write(1L << 40);
            writer.Write(3);
            writer.Write(1f);
            writer.Write(2f);
            writer.Write(3f);
            writer.Write((byte)9);
        });
        BuiltReader reader = new BuiltReader(file);

        reader.ReadHeader(0x1234u, 2, "rig");
        string name = reader.ReadText();
        string longer = reader.ReadText();
        bool flag = reader.ReadBool();
        long number = reader.ReadLong();
        float[] numbers = reader.ReadNumbers<float>();
        int at = reader.Position;
        byte last = reader.ReadBytes(1)[0];

        name.Should().Be("Hero");
        longer.Should().Be(letters);
        flag.Should().BeTrue();
        number.Should().Be(1L << 40);
        numbers.Should().Equal(1, 2, 3);
        at.Should().Be(file.Length - 1);
        last.Should().Be(9);
    }

    [Fact]
    public void SaysWhichVersionAnOlderFileIs()
    {
        byte[] file = Write(writer =>
        {
            writer.Write(0x1234u);
            writer.Write(1);
        });

        Action read = () => new BuiltReader(file).ReadHeader(0x1234u, 2, "rig");

        read.Should().Throw<InvalidDataException>().WithMessage("*version 1*version 2*");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    [InlineData(8)]
    public void SaysWhatAFileOfAnotherKindIsNot(int length)
    {
        byte[] file = new byte[length];

        Action read = () => new BuiltReader(file).ReadHeader(0x1234u, 2, "rig");

        read.Should().Throw<InvalidDataException>().WithMessage("The file is not a rig.");
    }

    [Theory]
    [InlineData(int.MaxValue)]
    [InlineData(-1)]
    [InlineData(4)]
    public void RefusesALengthTheFileDoesNotHoldBeforeItMakesTheList(int length)
    {
        byte[] file = Write(writer =>
        {
            writer.Write(length);
            writer.Write(1f);
            writer.Write(1f);
            writer.Write(1f);
        });
        long before = GC.GetAllocatedBytesForCurrentThread();

        Action read = () => new BuiltReader(file).ReadNumbers<float>();
        Action readKnown = () => new BuiltReader(file).ReadArray<long>(length);

        read.Should().Throw<InvalidDataException>();
        readKnown.Should().Throw<InvalidDataException>();
        long made = GC.GetAllocatedBytesForCurrentThread() - before;
        made.Should().BeLessThan(1_000_000);
    }

    [Fact]
    public void RefusesATextWhoseLengthHasNoEnd()
    {
        byte[] file = new byte[] { 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF };

        Action read = () => new BuiltReader(file).ReadText();

        read.Should().Throw<InvalidDataException>();
    }

    [Theory]
    [InlineData(float.NaN)]
    [InlineData(float.NegativeInfinity)]
    [InlineData(1e30f)]
    public void RefusesANumberThatIsNoneWhereverItStands(float number)
    {
        byte[] file = Write(writer => writer.Write(number));

        Action read = () => new BuiltReader(file).ReadNumber();

        read.Should().Throw<InvalidDataException>();
        for (int at = 0; at < 19; at++)
        {
            float[] numbers = new float[19];
            numbers[at] = number;
            Action check = () => BuiltReader.CheckNumbers(numbers);
            check.Should().Throw<InvalidDataException>();
        }

        BuiltReader.CheckNumbers(new float[] { 0, -1e9f, 1e9f, 2, 3, 4, 5, 6, 7 });
    }

    private static byte[] Write(Action<BinaryWriter> write)
    {
        using MemoryStream stream = new MemoryStream();
        BinaryWriter writer = new BinaryWriter(stream);
        write(writer);
        return stream.ToArray();
    }
}
