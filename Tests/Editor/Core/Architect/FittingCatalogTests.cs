using Straylight.Editor.Core.Architect;

namespace Straylight.Editor.Core.Tests.Architect;

public sealed class FittingCatalogTests
{
    private readonly FittingCatalogTestsBuilder _builder = new FittingCatalogTestsBuilder();

    [Fact]
    public void ReadsAFittingsOpeningAndPackFromItsTemplate()
    {
        FittingChoice? choice = FittingCatalog.Read(_builder.WindowPath, FittingCatalogTestsBuilder.Window);

        choice.Should().NotBeNull();
        choice!.Name.Should().Be("Window");
        choice.Pack.Should().Be("Fittings");
        choice.Width.Should().Be(1.2f);
        choice.Anchor.Should().Be("free");
        choice.Lift.Should().Be(0.9f);
    }

    [Fact]
    public void FindsNoFittingInATemplateWithoutTheRow()
    {
        FittingChoice? choice = FittingCatalog.Read("Templates/Lamp.slentity", FittingCatalogTestsBuilder.Lamp);

        choice.Should().BeNull();
    }
}
