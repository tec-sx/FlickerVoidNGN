using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using Straylight.Framework.Entities;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Levels.Tests;

/// <summary>What every component kind of every level holds to: a scene's save gives back each row as its file had it.</summary>
public sealed class ComponentKindTests : IDisposable
{
    private const float Close = 0.0001f;
    private const int FirstId = 0x1000;

    private readonly ComponentKindTestsBuilder _builder = new ComponentKindTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void EveryKindHasAnExampleWithEveryFieldItDeclares()
    {
        _builder.Build(KindExamples.Named);

        List<string> missing = new List<string>();
        foreach (ComponentKind kind in _builder.Game.Components.All)
        {
            HashSet<string> shown = new HashSet<string>();
            bool found = false;
            foreach (KindExample example in KindExamples.All)
            {
                if (example.Kind != kind.Name)
                {
                    continue;
                }

                found = true;
                using JsonDocument row = JsonDocument.Parse(example.Row);
                if (row.RootElement.ValueKind == JsonValueKind.Object)
                {
                    foreach (JsonProperty field in row.RootElement.EnumerateObject())
                    {
                        shown.Add(field.Name);
                    }
                }
            }

            if (!found)
            {
                missing.Add(kind.Name);
                continue;
            }

            string defaults;
            if (kind.TryGetDefaults(out defaults))
            {
                using JsonDocument fields = JsonDocument.Parse(defaults);
                foreach (JsonProperty field in fields.RootElement.EnumerateObject())
                {
                    if (!shown.Contains(field.Name))
                    {
                        missing.Add(kind.Name + "." + field.Name);
                    }
                }
            }
        }

        string.Join("\n", missing).Should().BeEmpty();
    }

    [Fact]
    public void ASavedSceneHasEveryExampleWhole()
    {
        StringBuilder entries = new StringBuilder(KindExamples.Named);
        for (int i = 0; i < KindExamples.All.Length; i++)
        {
            KindExample example = KindExamples.All[i];
            AppendEntry(entries, i, example.Kind, example.Row, example.Beside);
        }

        _builder.Build(entries.ToString());
        _builder.Warnings().Should().BeEmpty();

        List<string> differences = new List<string>();
        using JsonDocument saved = JsonDocument.Parse(_builder.Save());
        for (int i = 0; i < KindExamples.All.Length; i++)
        {
            KindExample example = KindExamples.All[i];
            string where = i.ToString(CultureInfo.InvariantCulture) + " " + example.Kind;
            JsonElement row;
            if (!TryFindRow(saved.RootElement, i, example.Kind, out row))
            {
                differences.Add(where + " is not written");
                continue;
            }

            using JsonDocument expected = JsonDocument.Parse(example.Row);
            Compare(where, expected.RootElement, row, differences);
            CompareAdded(where, _builder.Game.Components.Find(example.Kind)!, expected.RootElement, row, differences);
        }

        string.Join("\n", differences).Should().BeEmpty();
    }

    [Fact]
    public void ASavedSceneHasEveryRowItsKindRefusedAsItWas()
    {
        // The transform is every entity's, so a wrong one is told and its entity stands at the origin.
        const string Wrong = "\"wrong\"";
        List<string> kinds = new List<string>();
        foreach (KindExample example in KindExamples.All)
        {
            if (example.Kind != "transform" && !kinds.Contains(example.Kind))
            {
                kinds.Add(example.Kind);
            }
        }

        StringBuilder entries = new StringBuilder(KindExamples.Named);
        for (int i = 0; i < kinds.Count; i++)
        {
            AppendEntry(entries, i, kinds[i], Wrong, string.Empty);
        }

        _builder.Build(entries.ToString());
        string warnings = _builder.Warnings();

        List<string> lost = new List<string>();
        using JsonDocument saved = JsonDocument.Parse(_builder.Save());
        for (int i = 0; i < kinds.Count; i++)
        {
            JsonElement row;
            if (!TryFindRow(saved.RootElement, i, kinds[i], out row))
            {
                lost.Add(kinds[i] + " is not written");
            }
            else if (row.GetRawText() != Wrong)
            {
                lost.Add(kinds[i] + " is written as " + row.GetRawText());
            }

            if (!warnings.Contains("Example " + i.ToString(CultureInfo.InvariantCulture) + "'", StringComparison.Ordinal)
                && !warnings.Contains(GetId(i), StringComparison.Ordinal))
            {
                lost.Add(kinds[i] + " is not told");
            }
        }

        string.Join("\n", lost).Should().BeEmpty();
    }

    private static string GetId(int index)
    {
        return (FirstId + index).ToString("x16", CultureInfo.InvariantCulture);
    }

    private static void AppendEntry(StringBuilder entries, int index, string kind, string row, string beside)
    {
        entries.Append(",\n{ \"id\": \"").Append(GetId(index)).Append("\", \"name\": \"Example ").Append(index).Append("\", ");
        if (beside.Length > 0)
        {
            entries.Append(beside).Append(", ");
        }

        entries.Append('"').Append(kind).Append("\": ").Append(row).Append(" }");
    }

    private static bool TryFindRow(JsonElement scene, int index, string kind, out JsonElement row)
    {
        string id = GetId(index);
        foreach (JsonElement entry in scene.GetProperty("entities").EnumerateArray())
        {
            if (entry.GetProperty("id").GetString() == id)
            {
                return entry.TryGetProperty(kind, out row);
            }
        }

        row = default;
        return false;
    }

    /// <summary>Everything the file had is in the row, at its value.</summary>
    private static void Compare(string where, JsonElement expected, JsonElement written, List<string> differences)
    {
        if (expected.ValueKind != written.ValueKind)
        {
            differences.Add(where + " is " + written.GetRawText() + ", not " + expected.GetRawText());
            return;
        }

        switch (expected.ValueKind)
        {
            case JsonValueKind.Object:
                foreach (JsonProperty field in expected.EnumerateObject())
                {
                    JsonElement value;
                    if (written.TryGetProperty(field.Name, out value))
                    {
                        Compare(where + "." + field.Name, field.Value, value, differences);
                    }
                    else
                    {
                        differences.Add(where + "." + field.Name + " is lost");
                    }
                }

                break;
            case JsonValueKind.Array:
                if (expected.GetArrayLength() != written.GetArrayLength())
                {
                    differences.Add(where + " is " + written.GetRawText() + ", not " + expected.GetRawText());
                    break;
                }

                for (int i = 0; i < expected.GetArrayLength(); i++)
                {
                    Compare(where + "[" + i.ToString(CultureInfo.InvariantCulture) + "]", expected[i], written[i], differences);
                }

                break;
            case JsonValueKind.Number:
                if (MathF.Abs(expected.GetSingle() - written.GetSingle()) > Close)
                {
                    differences.Add(where + " is " + written.GetRawText() + ", not " + expected.GetRawText());
                }

                break;
            case JsonValueKind.String:
                if (expected.GetString() != written.GetString())
                {
                    differences.Add(where + " is " + written.GetRawText() + ", not " + expected.GetRawText());
                }

                break;
        }
    }

    /// <summary>A field the file did not have is only written at the default its kind declares, so it says nothing new.</summary>
    private static void CompareAdded(string where, ComponentKind kind, JsonElement expected, JsonElement written, List<string> differences)
    {
        string defaults;
        if (written.ValueKind != JsonValueKind.Object || !kind.TryGetDefaults(out defaults))
        {
            return;
        }

        using JsonDocument fields = JsonDocument.Parse(defaults);
        foreach (JsonProperty field in written.EnumerateObject())
        {
            JsonElement value;
            if (expected.ValueKind == JsonValueKind.Object && !expected.TryGetProperty(field.Name, out value)
                && fields.RootElement.TryGetProperty(field.Name, out value))
            {
                Compare(where + "." + field.Name + " (added)", value, field.Value, differences);
            }
        }
    }

    [Fact]
    public void AWrongValueInAnyRowIsToldAndLeavesOnlyNumbersThatHold()
    {
        _builder.Build(KindExamples.Named);
        List<string> faults = new List<string>();
        for (int i = 0; i < KindExamples.All.Length; i++)
        {
            KindExample example = KindExamples.All[i];
            if (example.Row.TrimStart()[0] == '{')
            {
                SweepRow(example, i.ToString(CultureInfo.InvariantCulture) + " " + example.Kind, faults);
            }
        }

        string.Join("\n", faults).Should().BeEmpty();
    }

    [Fact]
    public void AKindNamesTheNumbersThatAreWholeSoToolsKeepThemWhole()
    {
        _builder.Build(KindExamples.Named);
        List<string> faults = new List<string>();
        foreach (KindExample example in KindExamples.All)
        {
            JsonObject? row = JsonNode.Parse(example.Row) as JsonObject;
            if (row is null)
            {
                continue;
            }

            // An entity for each number of the row, with a fraction in it.
            List<string> numbers = new List<string>();
            StringBuilder entries = new StringBuilder("{ \"id\": \"0000000000000fff\", \"name\": \"First\" }");
            foreach (KeyValuePair<string, JsonNode?> field in row)
            {
                if (field.Value is null || field.Value.GetValueKind() != JsonValueKind.Number)
                {
                    continue;
                }

                JsonObject broken = row.DeepClone().AsObject();
                broken[field.Key] = Math.Floor(field.Value.GetValue<double>()) + 0.5;
                AppendEntry(entries, numbers.Count, example.Kind, broken.ToJsonString(), example.Beside);
                numbers.Add(field.Key);
            }

            string told;
            _builder.LoadAgain(entries.ToString(), out told);
            HashSet<string> whole = new HashSet<string>(StringComparer.Ordinal);
            foreach (string line in told.Split('\n'))
            {
                if (line.Contains("not a whole number", StringComparison.Ordinal))
                {
                    Match named = Regex.Match(line, "Example ([0-9]+)");
                    whole.Add(numbers[int.Parse(named.Groups[1].Value, CultureInfo.InvariantCulture)]);
                }
            }

            ComponentKind kind = _builder.Game.Components.Find(example.Kind)!;
            foreach (string number in numbers)
            {
                if (kind.IsWhole(number) != whole.Contains(number))
                {
                    faults.Add(example.Kind + "." + number + (whole.Contains(number) ? " is whole, which its kind doesn't say" : " is no whole number, which its kind says"));
                }
            }
        }

        string.Join("\n", faults).Should().BeEmpty();
    }

    // Every case of the row is an entity of one scene, loaded, drawn and written back.
    private void SweepRow(KindExample example, string where, List<string> faults)
    {
        List<SweepCase> cases = Sweep.Cases(example.Row);
        StringBuilder entries = new StringBuilder("{ \"id\": \"0000000000000fff\", \"name\": \"First\" }");
        for (int i = 0; i < cases.Count; i++)
        {
            // Apart from each other, so few are in the picture and it is drawn fast.
            string beside = example.Beside;
            if (example.Kind == "building")
            {
                beside = "\"transform\": { \"position\": [" + (i * 40).ToString(CultureInfo.InvariantCulture) + ", 0, 0] }";
            }

            AppendEntry(entries, i, example.Kind, cases[i].Json, beside);
        }

        string told;
        string written;
        try
        {
            written = _builder.LoadAgain(entries.ToString(), out told);
        }
        catch (Exception exception)
        {
            faults.Add(where + " threw " + exception.GetType().Name + ": " + exception.Message);
            return;
        }

        foreach (string line in told.Split('\n'))
        {
            if (line.Contains(" Error ", StringComparison.Ordinal) || line.Contains(" Critical ", StringComparison.Ordinal))
            {
                faults.Add(where + ": " + line);
            }
        }

        HashSet<string> named = new HashSet<string>(StringComparer.Ordinal);
        foreach (Match match in Regex.Matches(told, "Example ([0-9]+)"))
        {
            named.Add(match.Groups[1].Value);
        }

        using JsonDocument saved = JsonDocument.Parse(written);
        for (int i = 0; i < cases.Count; i++)
        {
            if (cases[i].WrongKind && !named.Contains(i.ToString(CultureInfo.InvariantCulture)) && !IsTakenToo(example.Kind, cases[i]))
            {
                faults.Add(where + ": " + cases[i] + " is not told");
            }
        }

        FindOddNumbers(where, saved.RootElement, cases, example.Kind, named, faults);
    }

    // One number scales every way alike, a fact takes any value, and a scope, a parameter and a place have any name.
    private static bool IsTakenToo(string kind, SweepCase item)
    {
        if (item.Value == Sweep.Misspelled && Regex.IsMatch(item.Path, "^(plays|parameters|places)\\.[A-Za-z]+$"))
        {
            return true;
        }

        if (kind == "toggle" && item.Path.EndsWith("Effects.0.value", StringComparison.Ordinal))
        {
            return true;
        }

        return kind == "transform" && item.Path == "scale" && item.WrongKind && JsonNode.Parse(item.Value)!.GetValueKind() == JsonValueKind.Number;
    }

    private static void FindOddNumbers(string where, JsonElement scene, List<SweepCase> cases, string kind, HashSet<string> named, List<string> faults)
    {
        foreach (JsonElement entry in scene.GetProperty("entities").EnumerateArray())
        {
            int index = int.Parse(entry.GetProperty("id").GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture) - FirstId;
            JsonElement row;
            bool told = named.Contains(index.ToString(CultureInfo.InvariantCulture));
            if (index >= 0 && !told && !IsTakenToo(kind, cases[index]) && entry.TryGetProperty(kind, out row) && HasOddNumber(row))
            {
                faults.Add(where + ": " + cases[index] + " is kept");
            }
        }
    }

    private static bool HasOddNumber(JsonElement value)
    {
        if (value.ValueKind == JsonValueKind.Number)
        {
            return Math.Abs(value.GetDouble()) > 1e9;
        }

        if (value.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty field in value.EnumerateObject())
            {
                if (HasOddNumber(field.Value))
                {
                    return true;
                }
            }
        }
        else if (value.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement item in value.EnumerateArray())
            {
                if (HasOddNumber(item))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
