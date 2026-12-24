using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;

namespace Straylight.Framework.Elements.Tree;

/// <summary>The models the elements on the screen read, block by block, and the reading itself.</summary>
internal sealed class ElementModels
{
    public ScopeRow[] Rows = new ScopeRow[32];

    private readonly ElementTree _tree;
    private readonly ViewProblems _problems;
    private readonly RangeTable _ranges = new RangeTable();

    public ElementModels(ElementTree tree, ViewProblems problems)
    {
        _tree = tree;
        _problems = problems;
    }

    /// <summary>Gives a new block its rows; what it shows is the model or text it was made for.</summary>
    public void Add(int block, object? item)
    {
        List<PlanScope> scopes = _tree.Blocks[block].Plan.Scopes;
        int first = _ranges.Take(scopes.Count);
        if (_ranges.Count > Rows.Length)
        {
            Array.Resize(ref Rows, Math.Max(_ranges.Count, Rows.Length * 2));
        }

        _tree.Blocks[block].Scopes = first;
        for (int i = 0; i < scopes.Count; i++)
        {
            PlanScope plan = scopes[i];
            int from = block;
            for (int outward = 0; outward < plan.Outward; outward++)
            {
                from = _tree.Blocks[from].Around;
            }

            ref ScopeRow row = ref Rows[first + i];
            row = default;
            row.Plan = plan;
            row.Source = _tree.Blocks[from].Scopes + plan.Source;
        }

        SetGiven(block, item);
    }

    public void Remove(int block)
    {
        ref BlockRow row = ref _tree.Blocks[block];
        int count = row.Plan.Scopes.Count;
        Array.Clear(Rows, row.Scopes, count);
        _ranges.Give(row.Scopes, count);
    }

    /// <summary>Has a block show another model or text.</summary>
    public void SetGiven(int block, object? item)
    {
        _tree.Blocks[block].Item = item;
        ViewModel? model = item as ViewModel;
        string? text = item as string;
        Set(ref Rows[_tree.Blocks[block].Scopes], model, text);
    }

    /// <summary>Looks whether what a row's readers show is still so; false when it is.</summary>
    public bool Refresh(int index)
    {
        ref ScopeRow row = ref Rows[index];
        if (row.Plan.Type != ScopeType.Given)
        {
            ref ScopeRow source = ref Rows[row.Source];
            ViewModel? model = source.Model;
            string? text = source.Text;
            if (row.Plan.Type == ScopeType.Property)
            {
                ViewValue value = default;
                Read(row.Source, row.Plan.Part!, ref value);
                model = null;
                text = null;
                if (value.Type == ViewValueType.Model)
                {
                    model = Unsafe.As<ViewModel>(value.Object);
                }
            }

            if (!ReferenceEquals(model, row.Model) || !ReferenceEquals(text, row.Text))
            {
                Set(ref row, model, text);
            }
        }

        int version = 0;
        if (row.Model != null)
        {
            version = row.Model.Version;
        }

        if (!row.IsNew && row.Seen == version)
        {
            return false;
        }

        row.IsNew = false;
        row.Seen = version;
        return true;
    }

    /// <summary>The row a part of a value is read from, for an element of a block.</summary>
    public int FindRow(int block, PlanPart part)
    {
        return _tree.Blocks[block].Scopes + part.Scope;
    }

    /// <summary>Puts what a part reads into the value, or the answer where the part asks.</summary>
    public void Read(int index, PlanPart part, ref ViewValue value)
    {
        ref ScopeRow row = ref Rows[index];
        ScopeReader? reader = row.Reader;
        value.Clear();
        if (part.Property == null)
        {
            if (row.Model != null)
            {
                value.Set(row.Model);
            }
            else
            {
                value.Set(row.Text);
            }
        }
        else if (reader != null && reader.Properties[part.Index] != ScopeReader.Missing)
        {
            int property = reader.Properties[part.Index];
            reader.Type.Read(row.Model!, property, ref value);
            if (value.Type == ViewValueType.Choice)
            {
                value.Object = FindName(reader.Type.Properties[property], (long)value.Number);
            }
        }

        if (part.Test != BindingTestType.None)
        {
            bool holds = Ask(part, reader, value);
            value.Set(holds);
        }
    }

    private static string? FindName(in ViewProperty property, long number)
    {
        for (int i = 0; i < property.Numbers.Length; i++)
        {
            if (property.Numbers[i] == number)
            {
                return property.Choices[i];
            }
        }

        return null;
    }

    private static bool Ask(PlanPart part, ScopeReader? reader, in ViewValue value)
    {
        if (part.Test == BindingTestType.IsGiven)
        {
            return value.IsGiven;
        }

        if (part.Test == BindingTestType.IsEmpty)
        {
            return !value.IsGiven;
        }

        bool isEqual = false;
        switch (value.Type)
        {
            case ViewValueType.Text:
                isEqual = string.Equals(Unsafe.As<string>(value.Object), part.Compared, StringComparison.Ordinal);
                break;
            case ViewValueType.Switch:
            case ViewValueType.Number:
            case ViewValueType.Choice:
                isEqual = value.Number == reader!.Compared[part.Index];
                break;
        }

        return isEqual == (part.Test == BindingTestType.IsEqual);
    }

    private void Set(ref ScopeRow row, ViewModel? model, string? text)
    {
        row.Model = model;
        row.Text = text;
        row.Reader = null;
        row.IsNew = true;
        if (model != null)
        {
            row.Reader = FindReader(row.Plan, model.ModelType);
        }
    }

    private ScopeReader FindReader(PlanScope plan, ViewModelType type)
    {
        List<ScopeReader> readers = plan.Readers;
        for (int i = 0; i < readers.Count; i++)
        {
            if (ReferenceEquals(readers[i].Type, type))
            {
                return readers[i];
            }
        }

        ScopeReader reader = new ScopeReader(type, plan);
        readers.Add(reader);
        for (int i = 0; i < reader.Properties.Length; i++)
        {
            string? property = plan.Parts[i].Property;
            if (reader.Properties[i] == ScopeReader.Missing && property != null)
            {
                _problems.Add(plan.Parts[i].Place!, type.Name + " has no '" + property + "'.");
            }
        }

        return reader;
    }
}
