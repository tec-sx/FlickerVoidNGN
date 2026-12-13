using FlickerVoid.EngineLegacy.Interaction.Interactables;

namespace FlickerVoid.EngineLegacy.Creations.Tests;

public sealed class PartOffersTests : IDisposable
{
    private readonly PartOffersTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void APartsOfferTakesItsKind()
    {
        _builder.WithToggle("door", new UsePoint { Kind = InteractableKinds.Door }).WithToggle("lever").Build();

        ActiveInteractable door = _builder.World.Get<ActiveInteractable>(_builder.Find("door"));
        ActiveInteractable lever = _builder.World.Get<ActiveInteractable>(_builder.Find("lever"));

        door.Definition.Kind.Should().Be(InteractableKinds.Door);
        lever.Definition.Kind.Should().Be(new InteractableDefinition().Kind, "a part without a kind is the root kind");
    }
}
