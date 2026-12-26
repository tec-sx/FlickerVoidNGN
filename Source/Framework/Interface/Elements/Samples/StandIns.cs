using System.Collections.Generic;
using System.Globalization;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Samples;

/// <summary>
/// Makes up what a view without a sample shows: each text the name of what is read there, three items in every list, and all that is
/// asked true.
/// </summary>
internal static class StandIns
{
    private const int Items = 3;

    public static SampleModel Create(SampleShape shape, SampleType type)
    {
        List<int> scopes = new List<int>();
        scopes.Add(0);
        return Create(shape, type, scopes);
    }

    private static SampleModel Create(SampleShape shape, SampleType type, List<int> scopes)
    {
        SampleModel model = new SampleModel(type);
        for (int i = 0; i < scopes.Count; i++)
        {
            int scope = scopes[i];
            List<TemplateBinding> bindings = shape.Template.Scopes[scope].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                AddValues(model, scope, bindings[binding]);
            }
        }

        for (int i = 0; i < shape.Names.Count; i++)
        {
            List<int> models = new List<int>();
            List<int> items = new List<int>();
            shape.FindInner(scopes, shape.Names[i], models, items);
            if (items.Count > 0)
            {
                object list = CreateList(shape, type, shape.Names[i], items);
                model.Values[i].SetList(list);
            }
            else if (models.Count > 0)
            {
                SampleModel inner = Create(shape, type, models);
                model.Values[i].Set(inner);
            }
        }

        for (int i = 0; i < scopes.Count; i++)
        {
            ShowFirst(model, shape.Template.Scopes[scopes[i]].Bindings);
        }

        return model;
    }

    // Pages show one of their list's items.
    private static void ShowFirst(SampleModel model, List<TemplateBinding> bindings)
    {
        for (int i = 0; i < bindings.Count; i++)
        {
            if (bindings[i].Attribute != ElementAttributeType.Shown)
            {
                continue;
            }

            for (int list = 0; list < bindings.Count; list++)
            {
                if (bindings[list].Node != bindings[i].Node || bindings[list].Attribute != ElementAttributeType.In)
                {
                    continue;
                }

                int items = model.ModelType.Find(bindings[list].Parts[0].Property!);
                int shown = model.ModelType.Find(bindings[i].Parts[0].Property!);
                SampleModel[]? models = model.Values[items].Object as SampleModel[];
                if (models != null)
                {
                    model.Values[shown].Set(models[0]);
                }
            }
        }
    }

    private static object CreateList(SampleShape shape, SampleType type, string name, List<int> scopes)
    {
        if (IsOfTexts(shape.Template, scopes))
        {
            string[] texts = new string[Items];
            for (int i = 0; i < Items; i++)
            {
                texts[i] = name + " " + (i + 1).ToString(CultureInfo.InvariantCulture);
            }

            return texts;
        }

        SampleModel[] models = new SampleModel[Items];
        for (int i = 0; i < Items; i++)
        {
            models[i] = Create(shape, type, scopes);
        }

        return models;
    }

    // Whether the items themselves are written, which only a text can be.
    private static bool IsOfTexts(ViewTemplate template, List<int> scopes)
    {
        for (int i = 0; i < scopes.Count; i++)
        {
            List<TemplateBinding> bindings = template.Scopes[scopes[i]].Bindings;
            for (int binding = 0; binding < bindings.Count; binding++)
            {
                if (bindings[binding].Attribute != ElementAttributeType.Text)
                {
                    continue;
                }

                TemplatePart[] parts = bindings[binding].Parts;
                for (int part = 0; part < parts.Length; part++)
                {
                    if (parts[part].Words == null && parts[part].Scope == scopes[i] && parts[part].Property == null)
                    {
                        return true;
                    }
                }
            }
        }

        return false;
    }

    private static void AddValues(SampleModel model, int scope, TemplateBinding binding)
    {
        for (int i = 0; i < binding.Parts.Length; i++)
        {
            TemplatePart part = binding.Parts[i];
            if (part.Scope != scope || part.Property == null)
            {
                continue;
            }

            ref ViewValue value = ref model.Values[model.ModelType.Find(part.Property)];
            if (part.Compared != null && (value.Type == ViewValueType.Nothing || value.Type == ViewValueType.Switch))
            {
                value.Set(part.Compared);
            }
            else if (binding.Attribute == ElementAttributeType.Text && part.Test == BindingTestType.None && part.Format == null)
            {
                value.Set(part.Property);
            }
            else if (binding.Attribute == ElementAttributeType.Text && part.Test == BindingTestType.None)
            {
                value.Set(1.0);
            }
            else if (value.Type == ViewValueType.Nothing && IsQuestion(binding, part))
            {
                value.Set(true);
            }
        }
    }

    private static bool IsQuestion(TemplateBinding binding, TemplatePart part)
    {
        if (part.Test != BindingTestType.None)
        {
            return true;
        }

        switch (binding.Attribute)
        {
            case ElementAttributeType.Checked:
            case ElementAttributeType.Enabled:
            case ElementAttributeType.Focusable:
            case ElementAttributeType.Class:
                return true;
            case ElementAttributeType.Style:
                return Styles.StyleProperties.IsSwitch(binding.Property);
            default:
                return false;
        }
    }
}
