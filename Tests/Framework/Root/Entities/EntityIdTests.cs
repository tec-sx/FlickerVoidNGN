using Straylight.Framework.Entities;

namespace Straylight.Framework.Tests.Entities;

public class EntityIdTests
{
    [Fact]
    public void ReadsAndWritesSixteenHexDigits()
    {
        EntityId id = EntityId.Parse("4f2a9c01d3e85b77");
        Span<char> text = stackalloc char[16];

        bool written = id.TryFormat(text, out int length);

        id.Value.Should().Be(0x4f2a9c01d3e85b77UL);
        written.Should().BeTrue();
        length.Should().Be(16);
        new string(text).Should().Be("4f2a9c01d3e85b77");
    }

    [Fact]
    public void WritesLeadingZeros()
    {
        EntityId id = new EntityId(0x2a);
        Span<char> text = stackalloc char[16];

        id.TryFormat(text, out int length);

        new string(text.Slice(0, length)).Should().Be("000000000000002a");
    }

    [Fact]
    public void ATooShortPlaceIsNotWritten()
    {
        EntityId id = new EntityId(1);
        Span<char> text = stackalloc char[8];

        id.TryFormat(text, out int length).Should().BeFalse();
        length.Should().Be(0);
    }

    [Fact]
    public void BadTextIsRefused()
    {
        Action shortText = () => EntityId.Parse("12ab");
        Action notHex = () => EntityId.Parse("4f2a9c01d3e85bzz");

        shortText.Should().Throw<FormatException>();
        notHex.Should().Throw<FormatException>();
        EntityId.TryParse("4F2A9C01D3E85B77", out EntityId upper).Should().BeTrue();
        upper.Value.Should().Be(0x4f2a9c01d3e85b77UL);
    }

    [Fact]
    public void ReadsUtf8TextAsCharactersAre()
    {
        EntityId.TryParse("4f2a9c01d3e85b77"u8, out EntityId id).Should().BeTrue();
        EntityId.TryParse("4f2a9c01d3e85b7"u8, out EntityId tooShort).Should().BeFalse();
        EntityId.TryParse("4f2a9c01d3e85bzz"u8, out EntityId notHex).Should().BeFalse();

        id.Value.Should().Be(0x4f2a9c01d3e85b77UL);
        tooShort.IsNone.Should().BeTrue();
        notHex.IsNone.Should().BeTrue();
    }

    [Fact]
    public void APlacedPartGetsTheSameIdOnEveryRun()
    {
        EntityId placement = new EntityId(0x1111);
        EntityId local = new EntityId(0x2);

        EntityId combined = placement.Combine(local);

        combined.Value.Should().Be(0x6a222462c111b477UL);
        combined.Should().Be(new EntityId(0x1111).Combine(new EntityId(0x2)));
    }

    [Fact]
    public void CombiningDependsOnWhichIsThePlacement()
    {
        EntityId a = new EntityId(0x1111);
        EntityId b = new EntityId(0x2222);

        a.Combine(b).Should().NotBe(b.Combine(a));
        a.Combine(b).Should().NotBe(a);
        a.Combine(b).Should().NotBe(EntityId.None);
    }

    [Fact]
    public void ZeroIsNone()
    {
        EntityId none = default;

        none.Should().Be(EntityId.None);
        none.IsNone.Should().BeTrue();
        new EntityId(1).IsNone.Should().BeFalse();
    }
}
