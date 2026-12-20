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
}
