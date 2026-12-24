using System;
using System.Collections.Generic;
using Microsoft.CodeAnalysis;

namespace Straylight.Tools.ViewGenerator;

/// <summary>The view models a project can show, found by their names with or without the namespace.</summary>
internal sealed class ModelNames
{
    private readonly Dictionary<string, INamedTypeSymbol?> _models = new Dictionary<string, INamedTypeSymbol?>(StringComparer.Ordinal);

    public ModelNames(Compilation compilation)
    {
        INamedTypeSymbol? model = compilation.GetTypeByMetadataName(ModelReader.ViewModel);
        if (model == null)
        {
            return;
        }

        Add(compilation.Assembly.GlobalNamespace);
        foreach (IAssemblySymbol assembly in compilation.SourceModule.ReferencedAssemblySymbols)
        {
            if (Uses(assembly, model.ContainingAssembly))
            {
                Add(assembly.GlobalNamespace);
            }
        }
    }

    /// <summary>The view model of a name; null for none, and for one that two have.</summary>
    public INamedTypeSymbol? Find(string name, out bool isShared)
    {
        INamedTypeSymbol? model;
        bool isKnown = _models.TryGetValue(name, out model);
        isShared = isKnown && model == null;
        return model;
    }

    private static bool Uses(IAssemblySymbol assembly, IAssemblySymbol used)
    {
        foreach (IModuleSymbol module in assembly.Modules)
        {
            foreach (AssemblyIdentity identity in module.ReferencedAssemblies)
            {
                if (identity.Name == used.Name)
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void Add(INamespaceSymbol space)
    {
        foreach (INamespaceSymbol inner in space.GetNamespaceMembers())
        {
            Add(inner);
        }

        foreach (INamedTypeSymbol type in space.GetTypeMembers())
        {
            if (type.TypeKind == TypeKind.Class && ModelReader.IsModel(type))
            {
                _models[type.ToDisplayString()] = type;
                INamedTypeSymbol? other;
                if (_models.TryGetValue(type.Name, out other) && !SymbolEqualityComparer.Default.Equals(other, type))
                {
                    _models[type.Name] = null;
                }
                else
                {
                    _models[type.Name] = type;
                }
            }
        }
    }
}
