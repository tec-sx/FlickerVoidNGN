using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Straylight.Framework.Entities;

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
}
