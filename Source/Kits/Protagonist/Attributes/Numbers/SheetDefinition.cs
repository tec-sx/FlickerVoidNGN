using System;
using Straylight.Framework.Rules;
using Straylight.Kits.Attributes.Modifiers;

namespace Straylight.Kits.Attributes.Numbers;

/// <summary>
/// What a person starts with (<c>"type": "sheet"</c>): the attributes that differ from their own starts, and the modifiers on from the
/// first, one named twice at its second level. A kept one is one person's for the whole game under this id, with or without an entity
/// in a scene: a protagonist, a companion. Any other is a pattern, and each entity that names it has numbers of its own.
/// </summary>
public sealed class SheetDefinition : Definition
{
    public bool Kept;
    public SheetValue[] Values = Array.Empty<SheetValue>();
    public DefinitionRef<ModifierDefinition>[] Modifiers = Array.Empty<DefinitionRef<ModifierDefinition>>();

    public override void OnLoaded(DefinitionLibrary library)
    {
        for (int i = 0; i < Values.Length; i++)
        {
            SheetValue value = Values[i];
            AttributeDefinition? attribute = value.Attribute.Value;
            if (attribute is null)
            {
                continue;
            }

            if (attribute.IsDerived)
            {
                library.Tell(this, "it sets '" + attribute.Name.Text + "', which is worked out from others.");
            }

            Ranges.Cut(library, this, "value", ref value.Value, -AttributeDefinition.MostNumber, AttributeDefinition.MostNumber);
        }

        for (int i = 0; i < Modifiers.Length; i++)
        {
            ModifierDefinition? modifier = Modifiers[i].Value;
            if (Kept && modifier is not null && modifier.Standing)
            {
                library.Tell(this, "it names '" + modifier.Name.Text + "', which stands on every kept sheet already.");
            }
        }
    }
}
