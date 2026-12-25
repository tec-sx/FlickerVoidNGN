using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Inspection;

/// <summary>Puts together what there is to tell of an element.</summary>
internal sealed class ReportWriter
{
    private const string OwnRule = "its tag";

    private readonly ElementTree _tree;
    private readonly ElementStyler _styler;
    private readonly ElementModels _models;
    private readonly StringBuilder _text = new StringBuilder();

    public ReportWriter(ElementTree tree, ElementStyler styler, ElementModels models)
    {
        _tree = tree;
        _styler = styler;
        _models = models;
    }

    public ElementReport Write(int node)
    {
        ElementReport report = new ElementReport();
        PlanNode plan = _tree.Plans[node];
        report.Name = Name(node);
        report.Position = _tree.Positions[node];
        report.Size = _tree.Sizes[node];
        report.States = _tree.States[node];
        _text.Clear();
        StateNames.Write(report.States, _text);
        report.StateNames = _text.ToString();
        AddTag(plan.Template.Element, report);
        for (int i = 0; i < plan.Template.Uses.Count; i++)
        {
            AddTag(plan.Template.Uses[i], report);
        }

        for (int around = _tree.Parents[node]; around != ElementTree.None; around = _tree.Parents[around])
        {
            string name = Name(around);
            report.Around.Add(name);
        }

        AddReadings(node, plan, report);
        AddRules(node, plan, report);
        return report;
    }

    private static void AddTag(MarkupElement tag, ElementReport report)
    {
        ReportLine line = new ReportLine(tag.Name, string.Empty, tag.Path, tag.Line, false);
        report.Tags.Add(line);
    }

    private string Name(int node)
    {
        PlanNode plan = _tree.Plans[node];
        TemplateNode template = plan.Template;
        _text.Clear();
        _text.Append(template.Element.Name);
        for (int i = 0; i < template.Classes.Count; i++)
        {
            _text.Append('.');
            _text.Append(template.Classes[i]);
        }

        foreach (KeyValuePair<string, ElementStates> timed in template.TimedClasses)
        {
            if ((_tree.States[node] & timed.Value) != 0)
            {
                _text.Append('.');
                _text.Append(timed.Key);
            }
        }

        if (plan.Id != null)
        {
            _text.Append('#');
            _text.Append(plan.Id);
        }

        return _text.ToString();
    }

    private void AddReadings(int node, PlanNode plan, ElementReport report)
    {
        int block = _tree.BlockOf[node];
        List<PlanScope> scopes = _tree.Blocks[block].Plan.Scopes;
        HashSet<MarkupAttribute> told = new HashSet<MarkupAttribute>();
        for (int i = 0; i < scopes.Count; i++)
        {
            List<PlanBinding> bindings = scopes[i].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                PlanBinding read = bindings[binding];
                if (read.Local != plan.Local || !told.Add(read.Place))
                {
                    continue;
                }

                string value = Read(block, read);
                ReportLine line = new ReportLine(read.Place.Name + "=\"" + read.Place.Value + "\"", value, read.Place.Path, read.Place.Line, false);
                report.Readings.Add(line);
            }
        }
    }

    private string Read(int block, PlanBinding binding)
    {
        _text.Clear();
        ViewValue value = default;
        for (int i = 0; i < binding.Parts.Length; i++)
        {
            PlanPart part = binding.Parts[i];
            if (part.Words != null)
            {
                _text.Append(part.Words);
                continue;
            }

            int row = _models.FindRow(block, part);
            _models.Read(row, part, ref value);
            Write(value);
        }

        return _text.ToString();
    }

    private void Write(in ViewValue value)
    {
        switch (value.Type)
        {
            case ViewValueType.Switch:
                if (value.Number != 0)
                {
                    _text.Append("true");
                    break;
                }

                _text.Append("false");
                break;
            case ViewValueType.Number:
                _text.Append(value.Number.ToString("0.###", CultureInfo.InvariantCulture));
                break;
            case ViewValueType.Point:
                _text.Append(value.Number.ToString("0.###", CultureInfo.InvariantCulture));
                _text.Append(' ');
                _text.Append(value.Second.ToString("0.###", CultureInfo.InvariantCulture));
                break;
            case ViewValueType.Color:
                _text.Append('#');
                _text.Append(BinaryPrimitives.ReverseEndianness(value.Color.Packed).ToString("x8", CultureInfo.InvariantCulture));
                break;
            case ViewValueType.Choice:
            case ViewValueType.Text:
                _text.Append((string?)value.Object);
                if (value.Key != null)
                {
                    _text.Append(" @");
                    _text.Append(value.Key);
                }

                break;
            case ViewValueType.Model:
                ViewModel model = (ViewModel)value.Object!;
                _text.Append(model.ModelType.Name);
                break;
            case ViewValueType.List:
                _text.Append(ViewList.GetCount(value.Object));
                _text.Append(" items");
                break;
            case ViewValueType.Object:
                _text.Append(value.Object);
                break;
        }
    }

    // From the last to the first, so what a later one says is known by the time an earlier one is told.
    private void AddRules(int node, PlanNode plan, ElementReport report)
    {
        List<StyleStep> steps = plan.Template.Steps;
        ulong holding = _styler.FindHolding(node, plan);
        int asked = 0;
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i].Needs.Length > 0)
            {
                asked++;
            }
        }

        List<StyleValue> said = new List<StyleValue>();
        for (int i = 0; i < plan.BoundStyles.Length; i++)
        {
            StyleValue given;
            if (_styler.TryRead(node, plan.BoundStyles[i], out given))
            {
                said.Add(given);
            }
        }

        for (int i = steps.Count - 1; i >= 0; i--)
        {
            StyleStep step = steps[i];
            bool holds = true;
            if (step.Needs.Length > 0)
            {
                asked--;
                holds = (holding & (1ul << asked)) != 0;
            }

            string name = OwnRule;
            string path = step.Declarations[0].Path;
            int line = step.Declarations[0].Line;
            if (step.Rule != null)
            {
                name = Name(step.Rule);
                line = step.Rule.Line;
            }

            ReportRule rule = new ReportRule(name, path, line, holds);
            for (int value = step.Values.Length - 1; value >= 0; value--)
            {
                StyleDeclaration declaration = step.Declarations[value];
                bool isOverruled = IsSaidLater(said, step.Values[value]);
                ReportLine written = new ReportLine(declaration.Name, declaration.Value, declaration.Path, declaration.Line, isOverruled);
                rule.Lines.Insert(0, written);
                if (holds)
                {
                    said.Add(step.Values[value]);
                }
            }

            report.Rules.Add(rule);
        }
    }

    private static bool IsSaidLater(List<StyleValue> said, in StyleValue value)
    {
        for (int i = 0; i < said.Count; i++)
        {
            StyleValue later = said[i];
            if (StyleOrder.Covers(later, value))
            {
                return true;
            }
        }

        return false;
    }

    private string Name(StyleRule rule)
    {
        _text.Clear();
        for (int i = 0; i < rule.Way.Length; i++)
        {
            if (i > 0)
            {
                _text.Append(' ');
            }

            StylePart part = rule.Way[i];
            _text.Append(part.Element);
            for (int name = 0; name < part.Classes.Count; name++)
            {
                _text.Append('.');
                _text.Append(part.Classes[name]);
            }

            StateNames.Write(part.States, _text);
        }

        return _text.ToString();
    }
}
