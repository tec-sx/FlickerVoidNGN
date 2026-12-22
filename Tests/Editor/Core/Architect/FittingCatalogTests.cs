using Straylight.Editor.Core.Architect;
using Straylight.Extensions.Presentation.Architect.Plans;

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
        choice.Opening.Width.Should().Be(1.2f);
        choice.Opening.Anchor.Should().Be(OpeningAnchorType.Free);
        choice.Opening.Lift.Should().Be(0.9f);
        choice.Opening.HasLook.Should().BeTrue();
    }

    [Fact]
    public void FindsNoFittingInATemplateWithoutTheRow()
    {
        FittingChoice? choice = FittingCatalog.Read("Templates/Lamp.slentity", FittingCatalogTestsBuilder.Lamp);

        choice.Should().BeNull();
    }
}
