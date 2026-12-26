using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Straylight.Tools.ViewGenerator;

/// <summary>Finds what a view can use of a class that derives from the Framework's <c>ViewModel</c>.</summary>
internal static class ModelReader
{
    public const string ViewModel = "Straylight.Framework.Elements.Models.ViewModel";

    public static bool IsModel(ITypeSymbol? type)
    {
        while (type != null)
        {
            if (IsNamed(type, "ViewModel", "Straylight.Framework.Elements.Models"))
            {
                return true;
            }

            type = type.BaseType;
        }

        return false;
    }

    /// <summary>The public and internal members of a view model and of what it derives from, the nearest of a name; none of any other type.</summary>
    public static List<ModelMember> Read(ITypeSymbol type)
    {
        List<ModelMember> members = new List<ModelMember>();
        if (!IsModel(type))
        {
            return members;
        }

        HashSet<string> names = new HashSet<string>();
        ITypeSymbol from = type;
        while (!IsNamed(from, "ViewModel", "Straylight.Framework.Elements.Models"))
        {
            bool isOurs = SymbolEqualityComparer.Default.Equals(from.ContainingAssembly, type.ContainingAssembly);
            foreach (ISymbol symbol in from.GetMembers())
            {
                bool isSeen = symbol.DeclaredAccessibility == Accessibility.Public
                    || (isOurs && (symbol.DeclaredAccessibility == Accessibility.Internal || symbol.DeclaredAccessibility == Accessibility.ProtectedOrInternal));
                if (!isSeen || symbol.IsStatic || symbol.IsImplicitlyDeclared || names.Contains(symbol.Name))
                {
                    continue;
                }

                ModelMember? member = Read(symbol, isOurs);
                if (member != null)
                {
                    names.Add(symbol.Name);
                    members.Add(member);
                }
            }

            from = from.BaseType!;
        }

        return members;
    }

    private static ModelMember? Read(ISymbol symbol, bool isOurs)
    {
        IPropertySymbol? property = symbol as IPropertySymbol;
        if (property != null)
        {
            if (property.IsIndexer || property.GetMethod == null || property.Name == "ModelType")
            {
                return null;
            }

            bool isWritable = property.SetMethod != null
                && !property.SetMethod.IsInitOnly
                && (property.SetMethod.DeclaredAccessibility == Accessibility.Public || (isOurs && property.SetMethod.DeclaredAccessibility == Accessibility.Internal));
            return Read(property.Name, property.Type, isWritable);
        }

        IFieldSymbol? field = symbol as IFieldSymbol;
        if (field != null)
        {
            return Read(field.Name, field.Type, false);
        }

        IMethodSymbol? method = symbol as IMethodSymbol;
        if (method == null || method.MethodKind != MethodKind.Ordinary || method.IsGenericMethod || method.IsOverride)
        {
            return null;
        }

        if (method.Parameters.Length == 0)
        {
            return new ModelMember(method.Name, ModelMemberType.Action, null, null, false);
        }

        // One that takes a model or a text is run with the list's item.
        ITypeSymbol taken = method.Parameters[0].Type;
        if (method.Parameters.Length == 1 && method.Parameters[0].RefKind == RefKind.None && IsItem(taken))
        {
            return new ModelMember(method.Name, ModelMemberType.Action, taken, null, false);
        }

        return null;
    }

    private static ModelMember? Read(string name, ITypeSymbol type, bool isWritable)
    {
        ITypeSymbol? item = null;
        ModelMemberType kind = ModelMemberType.Object;
        if (type.TypeKind == TypeKind.Enum)
        {
            kind = ModelMemberType.Choice;
        }
        else if (IsNumber(type.SpecialType))
        {
            kind = ModelMemberType.Number;
        }
        else if (type.SpecialType == SpecialType.System_Boolean)
        {
            kind = ModelMemberType.Switch;
        }
        else if (type.SpecialType == SpecialType.System_String || IsNamed(type, "LocalizedText", "Straylight.Framework.Texts"))
        {
            kind = ModelMemberType.Text;
        }
        else if (IsNamed(type, "Vector2", "System.Numerics"))
        {
            kind = ModelMemberType.Point;
        }
        else if (IsNamed(type, "PaintColor", "Straylight.Framework.Painting.Shapes"))
        {
            kind = ModelMemberType.Color;
        }
        else if (IsModel(type))
        {
            kind = ModelMemberType.Model;
        }
        else if (type.IsValueType)
        {
            // Nothing a view could show, and handing it on would make an object of it.
            return null;
        }
        else
        {
            item = FindItem(type);
            if (item != null)
            {
                kind = ModelMemberType.List;
            }
        }

        return new ModelMember(name, kind, type, item, isWritable);
    }

    // What the items of a list are that a view can show, or null for what is no such list.
    private static ITypeSymbol? FindItem(ITypeSymbol type)
    {
        IArrayTypeSymbol? array = type as IArrayTypeSymbol;
        if (array != null && IsItem(array.ElementType))
        {
            return array.ElementType;
        }

        INamedTypeSymbol? named = type as INamedTypeSymbol;
        if (named != null)
        {
            ITypeSymbol? own = FindListItem(named);
            if (own != null)
            {
                return own;
            }
        }

        foreach (INamedTypeSymbol listed in type.AllInterfaces)
        {
            ITypeSymbol? item = FindListItem(listed);
            if (item != null)
            {
                return item;
            }
        }

        return null;
    }

    private static ITypeSymbol? FindListItem(INamedTypeSymbol type)
    {
        bool isList = type.TypeArguments.Length == 1 && IsNamed(type, "IReadOnlyList", "System.Collections.Generic");
        if (isList && IsItem(type.TypeArguments[0]))
        {
            return type.TypeArguments[0];
        }

        return null;
    }

    private static bool IsItem(ITypeSymbol type)
    {
        return type.SpecialType == SpecialType.System_String || IsModel(type);
    }

    private static bool IsNumber(SpecialType type)
    {
        switch (type)
        {
            case SpecialType.System_Byte:
            case SpecialType.System_SByte:
            case SpecialType.System_Int16:
            case SpecialType.System_UInt16:
            case SpecialType.System_Int32:
            case SpecialType.System_UInt32:
            case SpecialType.System_Int64:
            case SpecialType.System_UInt64:
            case SpecialType.System_Single:
            case SpecialType.System_Double:
                return true;
            default:
                return false;
        }
    }

    private static bool IsNamed(ITypeSymbol type, string name, string space)
    {
        return type.Name == name && type.ContainingNamespace != null && type.ContainingNamespace.ToDisplayString() == space;
    }
}
