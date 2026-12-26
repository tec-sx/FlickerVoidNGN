using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Tools.ViewGenerator;

/// <summary>Compares what views read, set and run with what their models have.</summary>
internal sealed class ViewChecker
{
    /// <summary>What is wrong.</summary>
    public readonly List<Diagnostic> Found = new List<Diagnostic>();

    private readonly ViewSet _views;
    private readonly Compilation _compilation;
    private readonly ModelNames _names;
    private readonly HashSet<string> _told = new HashSet<string>(StringComparer.Ordinal);
    private readonly Dictionary<ITypeSymbol, List<ModelMember>> _members = new Dictionary<ITypeSymbol, List<ModelMember>>(SymbolEqualityComparer.Default);

    public ViewChecker(ViewSet views, Compilation compilation)
    {
        _views = views;
        _compilation = compilation;
        _names = new ModelNames(compilation);
    }

    public void Check(CancellationToken cancellation)
    {
        for (int i = 0; i < _views.Problems.Count; i++)
        {
            MarkupException wrong = _views.Problems[i];
            Tell(wrong.Path, wrong.Line, wrong.Column, wrong.Problem);
        }

        for (int i = 0; i < _views.Templates.Count; i++)
        {
            cancellation.ThrowIfCancellationRequested();
            Check(_views.Templates[i]);
        }
    }

    private void Check(ViewTemplate template)
    {
        ITypeSymbol?[] models = new ITypeSymbol?[template.Scopes.Count];
        models[0] = FindModel(template);
        for (int i = 1; i < models.Length; i++)
        {
            models[i] = FindModel(template, template.Scopes[i], models);
        }

        List<TemplateBinding> done = new List<TemplateBinding>();
        for (int i = 0; i < template.Scopes.Count; i++)
        {
            List<TemplateBinding> bindings = template.Scopes[i].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                if (!done.Contains(bindings[binding]))
                {
                    done.Add(bindings[binding]);
                    Check(template, bindings[binding], models);
                }
            }
        }
    }

    // The one the view's file names.
    private ITypeSymbol? FindModel(ViewTemplate template)
    {
        if (template.Model == null)
        {
            return null;
        }

        bool isShared;
        INamedTypeSymbol? model = _names.Find(template.Model, out isShared);
        if (model == null)
        {
            string problem = "there is no view model '" + template.Model + "'.";
            if (isShared)
            {
                problem = "more than one view model is called '" + template.Model + "'; name it with its namespace.";
            }

            MarkupElement root = template.Nodes[0].Element;
            Tell(template.Path, root.Line, root.Column, problem);
        }

        return model;
    }

    private ITypeSymbol? FindModel(ViewTemplate template, TemplateScope scope, ITypeSymbol?[] models)
    {
        if (scope.Property != null)
        {
            ModelMember? given = Find(models[scope.Parent], scope.Property);
            if (given != null && given.Type == ModelMemberType.Model)
            {
                return given.Symbol;
            }

            return null;
        }

        // The items of the list its Each or its Pages name.
        for (int i = 0; i < template.Scopes.Count; i++)
        {
            List<TemplateBinding> bindings = template.Scopes[i].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                TemplateBinding named = bindings[binding];
                if (named.Node != scope.Items || named.Attribute != ElementAttributeType.In || named.Parts[0].Property == null)
                {
                    continue;
                }

                ModelMember? list = Find(models[named.Parts[0].Scope], named.Parts[0].Property!);
                if (list != null)
                {
                    return list.Item;
                }
            }
        }

        return null;
    }

    private void Check(ViewTemplate template, TemplateBinding binding, ITypeSymbol?[] models)
    {
        for (int i = 0; i < binding.Parts.Length; i++)
        {
            TemplatePart part = binding.Parts[i];
            if (part.Words != null || part.Property == null)
            {
                continue;
            }

            ITypeSymbol? model = models[part.Scope];
            if (model == null)
            {
                TellGap(template, part.Scope, models, binding.Place);
                continue;
            }

            ModelMember? member = Find(model, part.Property);
            if (member == null)
            {
                Tell(binding.Place, Name(model) + " has no '" + part.Property + "' a view can use.");
                continue;
            }

            string? problem = FindProblem(template, binding, part, member, models);
            if (problem != null)
            {
                Tell(binding.Place, problem);
            }
        }
    }

    // A model that isn't known, as the one it is found from has no such model.
    private void TellGap(ViewTemplate template, int scope, ITypeSymbol?[] models, MarkupAttribute place)
    {
        TemplateScope at = template.Scopes[scope];
        while (at.Parent != TemplateScope.None && models[at.Parent] == null)
        {
            at = template.Scopes[at.Parent];
        }

        if (at.Parent == TemplateScope.None || at.Property == null)
        {
            return;
        }

        ITypeSymbol model = models[at.Parent]!;
        if (Find(model, at.Property) == null)
        {
            Tell(place, Name(model) + " has no '" + at.Property + "' a view can use.");
        }
        else
        {
            Tell(place, "'" + at.Property + "' is no view model.");
        }
    }

    private string? FindProblem(ViewTemplate template, TemplateBinding binding, TemplatePart part, ModelMember member, ITypeSymbol?[] models)
    {
        string name = "'" + member.Name + "'";
        bool isRun = binding.Attribute == ElementAttributeType.Press || binding.Attribute == ElementAttributeType.Accept;
        if (isRun)
        {
            if (member.Type != ModelMemberType.Action)
            {
                return name + " is no method, and only one can be run.";
            }

            return FindProblemOfItem(template, binding, member, models);
        }

        if (member.Type == ModelMemberType.Action)
        {
            return name + " is a method; a view runs one by press or accept.";
        }

        switch (binding.Attribute)
        {
            case ElementAttributeType.In:
                if (member.Type != ModelMemberType.List)
                {
                    return name + " is no list of view models or of texts.";
                }

                break;
            case ElementAttributeType.Model:
                if (member.Type != ModelMemberType.Model)
                {
                    return name + " is no view model.";
                }

                break;
            case ElementAttributeType.Value:
            case ElementAttributeType.Zoom:
            case ElementAttributeType.Center:
            case ElementAttributeType.Focused:
            case ElementAttributeType.Chosen:
                if (!member.IsWritable)
                {
                    return name + " can't be set, and '" + binding.Place.Name + "' sets it.";
                }

                if (template.Nodes[binding.Node].Type == ElementType.Field && member.Type != ModelMemberType.Text)
                {
                    return name + " is no text, and a Field's value is one.";
                }

                break;
        }

        return FindProblemOfTest(part, member, name);
    }

    // One that takes something is given the item of the innermost list its element lies in.
    private string? FindProblemOfItem(ViewTemplate template, TemplateBinding binding, ModelMember member, ITypeSymbol?[] models)
    {
        if (member.Symbol == null)
        {
            return null;
        }

        int around = template.Nodes[binding.Node].Parent;
        while (around != TemplateNode.None && template.Nodes[around].ItemScope == TemplateScope.None)
        {
            around = template.Nodes[around].Parent;
        }

        int scope = 0;
        if (around != TemplateNode.None)
        {
            scope = template.Nodes[around].ItemScope;
        }

        ITypeSymbol? item = models[scope];
        if (item == null || _compilation.HasImplicitConversion(item, member.Symbol))
        {
            return null;
        }

        return "'" + member.Name + "' takes " + Name(member.Symbol) + ", and here it is given " + Name(item) + ".";
    }

    private static string? FindProblemOfTest(TemplatePart part, ModelMember member, string name)
    {
        if (part.Test != BindingTestType.IsEqual && part.Test != BindingTestType.IsOther)
        {
            return null;
        }

        switch (member.Type)
        {
            case ModelMemberType.Text:
            case ModelMemberType.Switch:
                return null;
            case ModelMemberType.Number:
                double number;
                if (double.TryParse(part.Compared, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    return null;
                }

                return name + " is a number, and '" + part.Compared + "' is none.";
            case ModelMemberType.Choice:
                List<IFieldSymbol> choices = member.GetChoices()!;
                for (int i = 0; i < choices.Count; i++)
                {
                    if (choices[i].Name == part.Compared)
                    {
                        return null;
                    }
                }

                return Name(member.Symbol!) + " has no '" + part.Compared + "'.";
            default:
                return name + " can't be compared with words.";
        }
    }

    private ModelMember? Find(ITypeSymbol? model, string name)
    {
        if (model == null)
        {
            return null;
        }

        List<ModelMember>? members;
        if (!_members.TryGetValue(model, out members))
        {
            members = ModelReader.Read(model);
            _members.Add(model, members);
        }

        for (int i = 0; i < members.Count; i++)
        {
            if (members[i].Name == name)
            {
                return members[i];
            }
        }

        return null;
    }

    private static string Name(ITypeSymbol type)
    {
        ITypeSymbol plain = type.WithNullableAnnotation(NullableAnnotation.None);
        return plain.ToDisplayString(SymbolDisplayFormat.MinimallyQualifiedFormat);
    }

    private void Tell(MarkupAttribute place, string problem)
    {
        Tell(place.Path, place.Line, place.Column, problem);
    }

    // A component's mistake is there once, however many views use it.
    private void Tell(string path, int line, int column, string problem)
    {
        if (!_told.Add(path + line + ":" + column + problem))
        {
            return;
        }

        LinePosition start = new LinePosition(Math.Max(line - 1, 0), Math.Max(column - 1, 0));
        Location place = Location.Create(_views.Files.GetFullPath(path), default, new LinePositionSpan(start, start));
        Diagnostic told = Diagnostic.Create(Problems.View, place, problem);
        Found.Add(told);
    }
}
