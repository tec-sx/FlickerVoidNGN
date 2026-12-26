using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Elements.Samples;

/// <summary>One sample's file being read: what is wrong in it is told, and the rest is still shown.</summary>
internal sealed class SampleFile
{
    /// <summary>What names the view of a model that others read something of too.</summary>
    private const string ViewName = "view";

    private readonly string _path;
    private readonly string _text;
    private readonly SampleShape _shape;
    private readonly SampleType _type;
    private readonly SampleReader _reader;
    private readonly ViewLibrary _library;
    private readonly List<SampleReference> _references = new List<SampleReference>();

    public SampleFile(string path, string text, SampleShape shape, SampleType type, SampleReader reader, ViewLibrary library)
    {
        _path = path;
        _text = text;
        _shape = shape;
        _type = type;
        _reader = reader;
        _library = library;
    }

    public SampleModel Read()
    {
        SampleModel? root = null;
        try
        {
            using JsonDocument document = JsonDocument.Parse(_text, JsonFiles.DocumentOptions);
            root = ReadModel(document.RootElement);
        }
        catch (JsonException wrong)
        {
            int line = (int)wrong.LineNumber.GetValueOrDefault() + 1;
            int column = (int)wrong.BytePositionInLine.GetValueOrDefault() + 1;
            MarkupException told = new MarkupException(_path, line, column, "this is no JSON: " + wrong.Message);
            _library.Problems.Add(told);
        }

        if (root == null)
        {
            return new SampleModel(_type);
        }

        for (int i = 0; i < _references.Count; i++)
        {
            Resolve(_references[i], root);
        }

        return root;
    }

    private SampleModel ReadModel(JsonElement given)
    {
        SampleModel model = new SampleModel(_type);
        if (given.ValueKind != JsonValueKind.Object)
        {
            Tell(string.Empty, "a model is an object with the names the view reads.");
            return model;
        }

        foreach (JsonProperty property in given.EnumerateObject())
        {
            int index = _type.Find(property.Name);
            if (index < 0)
            {
                Tell(property.Name, "'" + property.Name + "' is read nowhere in " + _shape.Template.Path + ".");
                continue;
            }

            Read(property.Value, property.Name, model, index);
        }

        return model;
    }

    private void Read(JsonElement given, string name, SampleModel model, int property)
    {
        ref ViewValue value = ref model.Values[property];
        SampleUses uses = _shape.GetUses(name);
        ViewValueType compared = ViewValueType.Object;
        switch (given.ValueKind)
        {
            case JsonValueKind.True:
            case JsonValueKind.False:
                value.Set(given.ValueKind == JsonValueKind.True);
                compared = ViewValueType.Switch;
                break;
            case JsonValueKind.Number:
                value.Set(given.GetDouble());
                compared = ViewValueType.Number;
                break;
            case JsonValueKind.String:
                ReadWords(given.GetString()!, name, uses, model, property);
                return;
            case JsonValueKind.Object:
                SampleModel? inner = ReadObject(given, name, uses);
                value.Set(inner);
                return;
            case JsonValueKind.Array:
                ReadList(given, name, uses, model, property);
                return;
        }

        // What it is compared with is read as what it is.
        model.ModelType.Properties[property] = new ViewProperty(name, compared, true);
    }

    private void ReadWords(string words, string name, SampleUses uses, SampleModel model, int property)
    {
        ref ViewValue value = ref model.Values[property];
        if ((uses & SampleUses.Shown) != 0)
        {
            SampleModel? shown = ReadShown(words, name, null);
            value.Set(shown);
            return;
        }

        if ((uses & (SampleUses.Model | SampleUses.Picked)) != 0)
        {
            AddReference(model, property, SampleReference.None, words);
            return;
        }

        if (words.StartsWith('@'))
        {
            string key = words.Substring(1);
            LocalizedText text = new LocalizedText(key, _library.GetText(key), null);
            value.Set(text);
            return;
        }

        value.Set(words);
    }

    // A model of the view's own, or one a view of its own shows, whose other names are read here.
    private SampleModel? ReadObject(JsonElement given, string name, SampleUses uses)
    {
        JsonElement view;
        if ((uses & SampleUses.Shown) == 0)
        {
            return ReadModel(given);
        }

        if (!given.TryGetProperty(ViewName, out view) || view.ValueKind != JsonValueKind.String)
        {
            Tell(name, "'" + name + "' is shown by a view of its own: name it, \"" + name + "\": \"Hud/Speed\", or \"view\" in what is given.");
            return null;
        }

        List<string> names = new List<string>();
        foreach (JsonProperty property in given.EnumerateObject())
        {
            if (property.Name != ViewName)
            {
                names.Add(property.Name);
            }
        }

        SampleModel? shown = ReadShown(view.GetString()!, name, names);
        if (shown == null)
        {
            return null;
        }

        for (int i = 0; i < names.Count; i++)
        {
            JsonElement value = given.GetProperty(names[i]);
            Read(value, names[i], shown, shown.ModelType.Find(names[i]));
        }

        return shown;
    }

    private SampleModel? ReadShown(string view, string name, List<string>? names)
    {
        SampleModel? shown = null;
        string path = view + ViewFiles.ViewExtension;
        if (_library.Files.HasView(path))
        {
            shown = _reader.Read(path, names);
        }

        if (shown == null)
        {
            Tell(name, "'" + view + "' is no view that can be shown here, by its path and without its ending, such as Hud/Speed.");
        }

        return shown;
    }

    private void ReadList(JsonElement given, string name, SampleUses uses, SampleModel model, int property)
    {
        int count = given.GetArrayLength();
        List<SampleModel> models = new List<SampleModel>();
        List<string> texts = new List<string>();
        List<float> numbers = new List<float>();
        foreach (JsonElement item in given.EnumerateArray())
        {
            if (item.ValueKind == JsonValueKind.Number)
            {
                numbers.Add(item.GetSingle());
            }
            else if (item.ValueKind == JsonValueKind.Object)
            {
                SampleModel read = ReadModel(item);
                models.Add(read);
            }
            else if (item.ValueKind == JsonValueKind.String && (uses & SampleUses.ShownItems) != 0)
            {
                SampleModel? shown = ReadShown(item.GetString()!, name, null);
                if (shown != null)
                {
                    models.Add(shown);
                }
            }
            else if (item.ValueKind == JsonValueKind.String && (uses & SampleUses.Items) != 0)
            {
                // Found once all is read; till then it is one that says nothing.
                AddReference(model, property, models.Count, item.GetString()!);
                SampleModel unknown = new SampleModel(_type);
                models.Add(unknown);
            }
            else if (item.ValueKind == JsonValueKind.String)
            {
                texts.Add(item.GetString()!);
            }
        }

        ref ViewValue value = ref model.Values[property];
        if (numbers.Count == 2 && count == 2)
        {
            Vector2 point = new Vector2(numbers[0], numbers[1]);
            value.Set(point);
        }
        else if (texts.Count > 0 && texts.Count == count)
        {
            value.SetList(texts);
        }
        else if (texts.Count > 0 || numbers.Count > 0)
        {
            Tell(name, "'" + name + "' is a list of models or of texts, or a point of two numbers.");
        }
        else
        {
            value.SetList(models);
        }
    }

    private void AddReference(SampleModel model, int property, int item, string path)
    {
        SampleReference reference;
        reference.Model = model;
        reference.Property = property;
        reference.Item = item;
        reference.Path = path;
        _references.Add(reference);
    }

    // From the model that says it, or else from the outermost.
    private void Resolve(in SampleReference reference, SampleModel root)
    {
        object? found = Find(reference.Model, reference.Path);
        if (found == null)
        {
            found = Find(root, reference.Path);
        }

        ref ViewValue value = ref reference.Model.Values[reference.Property];
        SampleModel? model = found as SampleModel;
        string? text = found as string;
        if (model != null && reference.Item != SampleReference.None)
        {
            List<SampleModel> list = (List<SampleModel>)value.Object!;
            list[reference.Item] = model;
        }
        else if (model != null)
        {
            value.Set(model);
        }
        else if (text != null && reference.Item == SampleReference.None)
        {
            value.Set(text);
        }
        else
        {
            string name = _type.Properties[reference.Property].Name;
            Tell(name, "'" + reference.Path + "' is nothing the sample gives; one of a list's items is named by its place, Pages[1].");
        }
    }

    private static object? Find(SampleModel from, string path)
    {
        object? found = from;
        string[] steps = path.Split('.');
        for (int i = 0; i < steps.Length; i++)
        {
            SampleModel? model = found as SampleModel;
            if (model == null)
            {
                return null;
            }

            string name = steps[i];
            int place = -1;
            int bracket = name.IndexOf('[');
            if (bracket > 0 && name.EndsWith(']'))
            {
                string number = name.Substring(bracket + 1, name.Length - bracket - 2);
                if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out place))
                {
                    return null;
                }

                name = name.Remove(bracket);
            }

            int property = model.ModelType.Find(name);
            if (property < 0)
            {
                return null;
            }

            found = model.Values[property].Object;
            if (place >= ViewList.GetCount(found))
            {
                return null;
            }

            if (place >= 0)
            {
                found = ViewList.GetItem(found!, place);
            }
        }

        return found;
    }

    // Where a name is written first, as what reads JSON doesn't say where it found a value.
    private void Tell(string name, string problem)
    {
        int at = 0;
        if (name.Length > 0)
        {
            at = Math.Max(_text.IndexOf("\"" + name + "\"", StringComparison.Ordinal), 0);
        }

        int line = 1;
        int start = 0;
        for (int i = 0; i < at; i++)
        {
            if (_text[i] == '\n')
            {
                line++;
                start = i + 1;
            }
        }

        MarkupException told = new MarkupException(_path, line, at - start + 1, problem);
        _library.Problems.Add(told);
    }
}
