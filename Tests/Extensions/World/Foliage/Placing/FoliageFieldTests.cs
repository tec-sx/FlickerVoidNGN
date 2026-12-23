using System.Numerics;
using Straylight.Extensions.Foliage.Placing;

namespace Straylight.Extensions.Foliage.Tests.Placing;

public sealed class FoliageFieldTests
{
    private readonly FoliageField _field = new FoliageField();

    [Fact]
    public void ACopyKeepsItsPlaceToAMillimetreItsTurnAndItsSize()
    {
        FieldCopy copy = FieldCopy.Make(-70.1234f, 3.5f, 100.4321f, 1.5f, 1.3f, 7, 2, true, true);

        copy.GetX(-2).Should().BeApproximately(-70.1234f, 1e-3f);
        copy.GetZ(1).Should().BeApproximately(100.4321f, 1e-3f);
        copy.Height.Should().Be(3.5f);
        copy.GetTurn().Should().BeApproximately(1.5f, 0.013f);
        copy.GetScale().Should().BeApproximately(1.3f, 0.01f);
        copy.Entry.Should().Be(7);
        copy.Variant.Should().Be(2);
        copy.IsOnBody.Should().BeTrue();
        copy.IsByHand.Should().BeTrue();
        System.Runtime.InteropServices.Marshal.SizeOf<FieldCopy>().Should().Be(12);
    }

    [Fact]
    public void AFieldIsTheSameAfterItsFileInWhateverOrderItWasPainted()
    {
        FieldCopy first = FieldCopy.Make(1, 0, 2, 0, 1, 0, 0, false, false);
        FieldCopy second = FieldCopy.Make(30, 0, 5, 1, 2, 1, 1, false, false);
        FieldCopy far = FieldCopy.Make(-5, 1, -200, 1, 2, 1, 1, false, false);
        _field.Set(0, 0, new FieldCopy[] { second, first, second });
        _field.Set(-1, -4, new FieldCopy[] { far });
        FoliageField other = new FoliageField();
        other.Set(-1, -4, new FieldCopy[] { far });
        other.Set(0, 0, new FieldCopy[] { first, second });

        byte[] bytes = _field.Write();
        string? problem;
        FoliageField read = FoliageField.Read(bytes, out problem);

        problem.Should().BeNull();
        bytes.Should().Equal(other.Write());
        bytes.Length.Should().Be(16 + (2 * 12) + (3 * 12));
        read.Count.Should().Be(3, "two at one place are one");
        read.Get(0, 0).ToArray().Should().Equal(_field.Get(0, 0).ToArray());
        read.Find(-5, -200).Should().Be(0);
        read.Find(-5, -201).Should().Be(-1);
    }

    [Fact]
    public void AFileThatIsNoneCutShortOrOfAnotherVersionIsToldAndEmpty()
    {
        _field.Set(0, 0, new FieldCopy[] { FieldCopy.Make(1, 0, 2, 0, 1, 0, 0, false, false) });
        byte[] whole = _field.Write();
        byte[] cut = whole.AsSpan(0, whole.Length - 1).ToArray();
        byte[] newer = whole.AsSpan().ToArray();
        newer[4] = 9;
        byte[] lying = whole.AsSpan().ToArray();
        lying[24] = 200;

        foreach (byte[] bytes in new byte[][] { cut, newer, lying, new byte[3], Array.Empty<byte>() })
        {
            string? problem;
            FoliageField.Read(bytes, out problem).Count.Should().Be(0);
            problem.Should().NotBeNull();
        }
    }
}
