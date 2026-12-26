using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Json;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Samples;

/// <summary>
/// Writes samples of what a view shows now: what it reads of its models, and beside the views those models are shown by a sample of
/// each, so a page of the running game can be shown again without it.
/// </summary>
public sealed class SampleWriter
{
    /// <summary>The most items of a list that are written.</summary>
    private const int MostItems = 64;
    private const int LineLength = 140;

    private readonly ViewLibrary _library;

    // The models of the sample being written: all the scopes that read each, and where one is written that others can name.
    private readonly Dictionary<ViewModel, List<int>> _scopes = new Dictionary<ViewModel, List<int>>();
    private readonly Dictionary<ViewModel, string> _places = new Dictionary<ViewModel, string>();

    public SampleWriter(ViewLibrary library)
    {
        _library = library;
    }

    /// <summary>The files written, by their paths.</summary>
    public Dictionary<string, string> Files { get; } = new Dictionary<string, string>(StringComparer.Ordinal);

    /// <summary>Writes the sample of a view with a model, and those of the views in it that show models of their own.</summary>
    public void Write(string view, ViewModel model)
    {
        string path = SampleReader.GetPath(view);
        ViewPlan? plan = _library.FindPlan(view);
        if (plan == null || Files.ContainsKey(path))
        {
            return;
        }

        // Known before it is written, as a model may be shown in itself.
        Files.Add(path, string.Empty);
        List<KeyValuePair<string, ViewModel>> shown = new List<KeyValuePair<string, ViewModel>>();
        SampleShape shape = new SampleShape(plan.Template);
        List<int> scopes = new List<int>();
        scopes.Add(0);
        _scopes.Clear();
        _places.Clear();
        _places.Add(model, string.Empty);
        FindPlaces(shape, scopes, model, string.Empty);
        Files[path] = WriteModel(shape, model, string.Empty, 0, shown) + "\n";
        for (int i = 0; i < shown.Count; i++)
        {
            Write(shown[i].Key, shown[i].Value);
        }
    }

    // Goes through all that is read, once for each scope that reads a model.
    private void FindPlaces(SampleShape shape, List<int> reading, ViewModel model, string path)
    {
        List<int>? known;
        if (!_scopes.TryGetValue(model, out known))
        {
            known = new List<int>();
            _scopes.Add(model, known);
        }

        List<int> scopes = new List<int>();
        for (int i = 0; i < reading.Count; i++)
        {
            if (!known.Contains(reading[i]))
            {
                known.Add(reading[i]);
                scopes.Add(reading[i]);
            }
        }

        for (int i = 0; i < shape.Names.Count && scopes.Count > 0; i++)
        {
            ViewValue value;
            if (!TryRead(shape, scopes, model, shape.Names[i], out value))
            {
                continue;
            }

            List<int> models = new List<int>();
            List<int> items = new List<int>();
            shape.FindInner(scopes, shape.Names[i], models, items);
            string place = Join(path, shape.Names[i]);
            if (value.Type == ViewValueType.Model)
            {
                FindPlaces(shape, models, (ViewModel)value.Object!, place);
                continue;
            }

            IReadOnlyList<ViewModel>? list = value.Object as IReadOnlyList<ViewModel>;
            for (int item = 0; list != null && item < list.Count && item < MostItems; item++)
            {
                string at = place + "[" + item.ToString(CultureInfo.InvariantCulture) + "]";
                _places.TryAdd(list[item], at);
                FindPlaces(shape, items, list[item], at);
            }
        }
    }

    private string WriteModel(SampleShape shape, ViewModel model, string path, int depth, List<KeyValuePair<string, ViewModel>> shown)
    {
        List<int> scopes = _scopes[model];
        List<string> written = new List<string>();
        for (int i = 0; i < shape.Names.Count; i++)
        {
            string name = shape.Names[i];
            ViewValue value;
            if (!TryRead(shape, scopes, model, name, out value))
            {
                continue;
            }

            // The items of a list say only what each has, as there may be many of them.
            string? text = WriteValue(shape, scopes, model, name, value, path, depth + 1, shown);
            if (text != null && !(path.EndsWith(']') && (text == "false" || text == "\"\"")))
            {
                written.Add(Quote(name) + ": " + text);
            }
        }

        return Enclose('{', '}', written, depth);
    }

    private string? WriteValue(
        SampleShape shape,
        List<int> scopes,
        ViewModel model,
        string name,
        in ViewValue value,
        string path,
        int depth,
        List<KeyValuePair<string, ViewModel>> shown)
    {
        switch (value.Type)
        {
            case ViewValueType.Switch:
                if (value.Number != 0)
                {
                    return "true";
                }

                return "false";
            case ViewValueType.Number:
                return WriteNumber(value.Number);
            case ViewValueType.Choice:
                return Quote(FindChoice(model, name, (long)value.Number));
            case ViewValueType.Text:
                return Quote(GetWords(value));
            case ViewValueType.Point:
                return "[" + WriteNumber(value.Number) + ", " + WriteNumber(value.Second) + "]";
            case ViewValueType.Color:
                return Quote("#" + BinaryPrimitives.ReverseEndianness(value.Color.Packed).ToString("x8", CultureInfo.InvariantCulture));
            case ViewValueType.List:
                return WriteList(shape, name, value.Object!, path, depth, shown);
            case ViewValueType.Model:
                return WriteInner(shape, scopes, name, (ViewModel)value.Object!, path, depth, shown);
            default:
                return null;
        }
    }

    private string? WriteInner(SampleShape shape, List<int> scopes, string name, ViewModel inner, string path, int depth, List<KeyValuePair<string, ViewModel>> shown)
    {
        SampleUses uses = shape.GetUses(name);
        List<int> models = new List<int>();
        List<int> items = new List<int>();
        shape.FindInner(scopes, name, models, items);
        if ((uses & SampleUses.Shown) != 0)
        {
            string? view = NameView(shape.FindView(name), inner, shown);
            if (view == null || models.Count == 0)
            {
                return view;
            }

            // Its other names are read here, not by its own view.
            string read = WriteModel(shape, inner, Join(path, name), depth, shown);
            if (read == "{}")
            {
                return view;
            }

            return string.Concat("{ \"view\": ", view, ",", read.AsSpan(1));
        }

        string? place;
        if (_places.TryGetValue(inner, out place))
        {
            // The outermost has no name to call it by.
            if (place.Length == 0)
            {
                return null;
            }

            string around = path + ".";
            if (path.Length > 0 && place.StartsWith(around, StringComparison.Ordinal))
            {
                place = place.Substring(around.Length);
            }

            return Quote(place);
        }

        if (models.Count == 0)
        {
            return null;
        }

        string at = Join(path, name);
        _places.Add(inner, at);
        return WriteModel(shape, inner, at, depth, shown);
    }

    private string? WriteList(SampleShape shape, string name, object list, string path, int depth, List<KeyValuePair<string, ViewModel>> shown)
    {
        bool isShown = (shape.GetUses(name) & SampleUses.ShownItems) != 0;
        List<string> written = new List<string>();
        int count = Math.Min(ViewList.GetCount(list), MostItems);
        for (int i = 0; i < count; i++)
        {
            object? item = ViewList.GetItem(list, i);
            ViewModel? model = item as ViewModel;
            string? text;
            if (model == null)
            {
                text = Quote((string)item!);
            }
            else if (isShown)
            {
                text = NameView(shape.FindView(name), model, shown);
            }
            else
            {
                // One that lies in another list too is written there and named here.
                string at = Join(path, name) + "[" + i.ToString(CultureInfo.InvariantCulture) + "]";
                text = Quote(_places[model]);
                if (_places[model] == at)
                {
                    text = WriteModel(shape, model, at, depth + 1, shown);
                }
            }

            if (text != null)
            {
                written.Add(text);
            }
        }

        return Enclose('[', ']', written, depth);
    }

    // The path of the view a model is shown by, without its ending; its own sample is written after this one.
    private string? NameView(string? named, ViewModel model, List<KeyValuePair<string, ViewModel>> shown)
    {
        string? view = named;
        if (view == null)
        {
            view = _library.FindViewFor(model.ModelType);
        }

        if (view == null)
        {
            return null;
        }

        shown.Add(new KeyValuePair<string, ViewModel>(view, model));
        return Quote(view.Remove(view.Length - ViewFiles.ViewExtension.Length));
    }

    private string GetWords(in ViewValue value)
    {
        string words = (string)value.Object!;
        if (value.Key == null)
        {
            return words;
        }

        // By its key where the game knows it by that alone, so it is read in any language.
        if (_library.IsKnown(value.Key))
        {
            return "@" + value.Key;
        }

        return _library.GetText(value.Key, words);
    }

    // Whether the scopes read a name of a model, and what that says it is.
    private static bool TryRead(SampleShape shape, List<int> scopes, ViewModel model, string name, out ViewValue value)
    {
        value = default;
        int property = model.ModelType.Find(name);
        if (property < 0 || model.ModelType.Properties[property].Type == ViewValueType.Action || !shape.IsRead(scopes, name))
        {
            return false;
        }

        model.ModelType.Read(model, property, ref value);
        return value.Type != ViewValueType.Nothing;
    }

    private static string FindChoice(ViewModel model, string name, long number)
    {
        int index = model.ModelType.Find(name);
        ref readonly ViewProperty property = ref model.ModelType.Properties[index];
        int choice = Array.IndexOf(property.Numbers, number);
        if (choice < 0)
        {
            return string.Empty;
        }

        return property.Choices[choice];
    }

    private static string WriteNumber(double number)
    {
        return Math.Round(number, 3).ToString("0.###", CultureInfo.InvariantCulture);
    }

    private static string Quote(string words)
    {
        JsonEncodedText encoded = JsonEncodedText.Encode(words, JavaScriptEncoder.UnsafeRelaxedJsonEscaping);
        return "\"" + encoded.ToString() + "\"";
    }

    private static string Join(string path, string name)
    {
        if (path.Length == 0)
        {
            return name;
        }

        return path + "." + name;
    }

    // On one line where it fits on one, else a line for each.
    private static string Enclose(char open, char close, List<string> written, int depth)
    {
        if (written.Count == 0)
        {
            return open.ToString() + close.ToString();
        }

        string line = open + " " + string.Join(", ", written) + " " + close;
        if (depth > 0 && line.Length + (depth * 2) <= LineLength && !line.Contains('\n'))
        {
            return line;
        }

        string indent = "\n" + new string(' ', (depth + 1) * 2);
        return open + indent + string.Join("," + indent, written) + ",\n" + new string(' ', depth * 2) + close;
    }
}
