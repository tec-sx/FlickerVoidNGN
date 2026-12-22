using Straylight.Framework.Rules;

namespace Straylight.Kits.Inventory.Items;

/// <summary>An item a rule names by its id, found in the data the first time the rule is asked, as rules are read before all the data is.</summary>
public sealed class ItemReference
{
    public readonly Tag Id;

    private readonly DefinitionLibrary _definitions;
    private ItemDefinition? _item;

    public ItemReference(Tag id, DefinitionLibrary definitions)
    {
        Id = id;
        _definitions = definitions;
    }

    /// <summary>The item; null when the data has none of the id.</summary>
    public ItemDefinition? Find()
    {
        if (_item is null)
        {
            _definitions.TryGet<ItemDefinition>(Id, out _item);
        }

        return _item;
    }
}
