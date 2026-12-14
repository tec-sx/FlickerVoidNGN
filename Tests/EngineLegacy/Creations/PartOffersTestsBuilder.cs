using Arch.Core;

using FlickerVoid.EngineLegacy.Interaction.Interactables;
using FlickerVoid.EngineLegacy.Interaction.Toggles;
using FlickerVoid.EngineLegacy.Runtime.Components;
using FlickerVoid.EngineLegacy.Runtime.Events;

namespace FlickerVoid.EngineLegacy.Creations.Tests;

/// <summary>Builds the part offers under test over the parts builder's world, playing, with a placed creation of the parts given.</summary>
internal sealed class PartOffersTestsBuilder : IDisposable
{
    private readonly CreationPartsTestsBuilder _parts = new();
    private readonly List<PartData> _described = [];

    public PartOffersTestsBuilder()
    {
        Offers = new PartOffers(_parts.World, _parts.Spawner.Lifecycle, new EventBus());
    }

    public World World => _parts.World;

    public PartOffers Offers { get; }

    public Entity Root { get; private set; }

    /// <summary>Adds a part with a toggle, and the use point when one is given.</summary>
    public PartOffersTestsBuilder WithToggle(string id, UsePoint? use = null)
    {
        Toggle toggle = new() { Action = new("Interaction.Action.Toggle") };
        PartData part = new PartData(id, new Transform()).With(toggle);
        if (use is { } point)
        {
            part.With(point);
        }

        _described.Add(part);
        return this;
    }

    public PartOffersTestsBuilder Build()
    {
        _parts.Redescribe([.. _described]);
        _parts.Spawner.Lifecycle.Play(_parts.World);
        Root = _parts.Place(System.Numerics.Vector3.Zero);
        return this;
    }

    public Entity Find(string id) => _parts.Parts.Find(Root, id);

    public void Dispose() => _parts.Dispose();
}
