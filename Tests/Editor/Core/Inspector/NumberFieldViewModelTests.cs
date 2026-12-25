using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Tests.Inspector;

public sealed class NumberFieldViewModelTests
{
    private readonly NumberFieldViewModelTestsBuilder _builder = new NumberFieldViewModelTestsBuilder();

    [Fact]
    public void ANumberWithOnlyALowestStopsThereAndWritesIt()
    {
        NumberFieldViewModel density = (NumberFieldViewModel)_builder.Build("density");

        density.Value = -3;

        density.Should().NotBeOfType<RangedNumberFieldViewModel>("a number with no highest has no slider");
        density.Value.Should().Be(0);
        _builder.Held("density").Should().Be(0);
    }

    [Fact]
    public void ANumberWithBothEndsIsASliderBetweenThem()
    {
        FieldViewModel softness = _builder.Build("edgeSoftness");

        softness.Should().BeOfType<RangedNumberFieldViewModel>();
        ((RangedNumberFieldViewModel)softness).Highest.Should().Be(1);
    }

    [Fact]
    public void ANumberTheKindNamesNoRangeForIsFree()
    {
        NumberFieldViewModel color = (NumberFieldViewModel)_builder.Build("color");

        color.Value = -4;

        color.Value.Should().Be(-4);
    }

    [Fact]
    public void AWholeNumberStaysWholeWhateverItIsDraggedTo()
    {
        NumberFieldViewModel order = (NumberFieldViewModel)_builder.Build("order");

        order.Value.Should().Be(3);
        order.Value = 4.667;

        _builder.HeldJson("order").Should().Be("5");
        order.Refresh();
        order.Value.Should().Be(5);
    }

    [Fact]
    public void AWholeNumberWideOfRangeGoesByOnesAndANarrowOneFillsTheSamePath()
    {
        RangedNumberFieldViewModel order = (RangedNumberFieldViewModel)_builder.Build("order");
        RangedNumberFieldViewModel sides = (RangedNumberFieldViewModel)_builder.Build("sides");

        order.DragStep.Should().Be(1);
        sides.DragStep.Should().Be(0.1);
    }
}
