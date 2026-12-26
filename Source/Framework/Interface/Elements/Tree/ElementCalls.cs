using System;
using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Tree;

/// <summary>What elements tell their models: that something was pressed, and what a value is now.</summary>
internal sealed class ElementCalls
{
    private readonly ElementTree _tree;
    private readonly ElementModels _models;
    private readonly ViewProblems _problems;

    public ElementCalls(ElementTree tree, ElementModels models, ViewProblems problems)
    {
        _tree = tree;
        _models = models;
        _problems = problems;
    }

    /// <summary>Runs the method an element's attribute names; what it throws is told, and the interface goes on.</summary>
    public void Run(int node, PlanBinding binding)
    {
        ViewModel? model;
        ViewModelType? type;
        int method = Find(node, binding, out model, out type);
        if (method < 0)
        {
            return;
        }

        try
        {
            object? item = _tree.Blocks[_tree.BlockOf[node]].Item;
            type!.Run(model!, method, item);
        }
        catch (Exception thrown)
        {
            Tell(binding, thrown);
        }
    }

    /// <summary>Gives the property an element's attribute names a value.</summary>
    public void Write(int node, PlanBinding binding, in ViewValue value)
    {
        ViewModel? model;
        ViewModelType? type;
        int property = Find(node, binding, out model, out type);
        if (property < 0)
        {
            return;
        }

        try
        {
            type!.Write(model!, property, value);
        }
        catch (Exception thrown)
        {
            Tell(binding, thrown);
        }
    }

    private int Find(int node, PlanBinding binding, out ViewModel? model, out ViewModelType? type)
    {
        model = null;
        type = null;
        PlanPart part = binding.Parts[0];
        if (part.Property == null)
        {
            return -1;
        }

        int block = _tree.BlockOf[node];
        ref ScopeRow row = ref _models.Rows[_models.FindRow(block, part)];
        if (row.Reader == null || row.Reader.Properties[part.Index] == ScopeReader.Missing)
        {
            return -1;
        }

        model = row.Model;
        type = row.Reader.Type;
        return row.Reader.Properties[part.Index];
    }

    private void Tell(PlanBinding binding, Exception thrown)
    {
        string told = thrown.ToString();
        _problems.Add(binding.Place, "'" + binding.Parts[0].Property + "' threw " + told);
    }
}
