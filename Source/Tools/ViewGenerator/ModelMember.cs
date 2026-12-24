using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Straylight.Tools.ViewGenerator;

/// <summary>A property or method of a view model as a view can use it.</summary>
internal sealed class ModelMember
{
    public readonly string Name;
    public readonly ModelMemberType Type;

    /// <summary>The property's type, or what the method takes; null for a method that takes nothing.</summary>
    public readonly ITypeSymbol? Symbol;

    /// <summary>What a list's items are, or null.</summary>
    public readonly ITypeSymbol? Item;

    public readonly bool IsWritable;

    public ModelMember(string name, ModelMemberType type, ITypeSymbol? symbol, ITypeSymbol? item, bool isWritable)
    {
        Name = name;
        Type = type;
        Symbol = symbol;
        Item = item;
        IsWritable = isWritable;
    }

    /// <summary>An enum's names, or null for what is none.</summary>
    public List<IFieldSymbol>? GetChoices()
    {
        if (Type != ModelMemberType.Choice)
        {
            return null;
        }

        List<IFieldSymbol> choices = new List<IFieldSymbol>();
        foreach (ISymbol member in Symbol!.GetMembers())
        {
            IFieldSymbol? field = member as IFieldSymbol;
            if (field != null && field.HasConstantValue)
            {
                choices.Add(field);
            }
        }

        return choices;
    }
}
