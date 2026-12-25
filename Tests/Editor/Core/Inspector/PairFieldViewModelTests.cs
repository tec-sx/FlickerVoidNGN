using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class PairFieldViewModelTests
{
    private readonly PairFieldViewModelTestsBuilder _builder = new PairFieldViewModelTestsBuilder();

    [Fact]
    public void TwoNumbersAreEditedOneByOneAndWrittenTogether()
    {
        PairFieldViewModel tiling = _builder.Build("tiling");
        tiling.Label.Should().Be("Tiling");
        tiling.IsReadOnly.Should().BeFalse();
        tiling.First.Should().Be(1);
        tiling.Second.Should().Be(2.35, "it shows as it was written");

        tiling.First = 4;

        tiling.First.Should().Be(4);
        tiling.Second.Should().Be(2.35);
        _builder.Held().Should().Be("""{"tiling":[4,2.35],"altitude":[0,40],"material":"Tar.slmat"}""");
    }

    [Fact]
    public void EachIsHeldInsideTheRangeTheirKindNames()
    {
        PairFieldViewModel tiling = _builder.Build("tiling");
        tiling.Lowest.Should().Be(0.01);
        tiling.Highest.Should().Be(1000);

        tiling.First = -2;
        tiling.Second = 5000;

        tiling.First.Should().Be(0.01);
        tiling.Second.Should().Be(1000);
        _builder.Held().Should().Contain("[0.01,1000]");
    }

    [Fact]
    public void APairWithNoRangeIsFree()
    {
        PairFieldViewModel altitude = _builder.Build("altitude");

        altitude.First = -12.5;

        altitude.Lowest.Should().Be(double.NegativeInfinity);
        _builder.Held().Should().Contain("[-12.5,40]");
    }

    [Fact]
    public void WhatChangedElsewhereShowsAndIsNotWrittenBack()
    {
        PairFieldViewModel tiling = _builder.Build("tiling");
        List<string?> told = new List<string?>();
        tiling.PropertyChanged += (sender, change) => told.Add(change.PropertyName);
        _builder.Hold("tiling", "[6, 0.5]");

        tiling.Refresh();

        tiling.First.Should().Be(6);
        tiling.Second.Should().Be(0.5);
        told.Should().Contain(new string?[] { "First", "Second" });
        _builder.Writes.Should().Be(0);
        tiling.First = 6;
        _builder.Writes.Should().Be(0, "nothing changed");
    }

    [Fact]
    public void ANumberThatIsNoneIsLeftOut()
    {
        PairFieldViewModel tiling = _builder.Build("tiling");

        tiling.First = double.NaN;

        tiling.First.Should().Be(1);
        _builder.Writes.Should().Be(0);
    }
}
