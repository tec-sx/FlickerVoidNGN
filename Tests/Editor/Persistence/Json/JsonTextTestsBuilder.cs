using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Straylight.Editor.Persistence.Tests.Json;

/// <summary>Makes a random file with comments, blank lines and trailing commas anywhere, and a random change of its values.</summary>
internal sealed class JsonTextTestsBuilder
{
    private static readonly string[] Gaps = ["", " ", "\n", "\n\n  ", " /* c */ ", " // c\n", "\n  // c\n\n  // d\n  ", "/* a\n b */", " // c, \"x\": [\n\n"];

    private readonly Random _random;
    private readonly JsonObject _values;

    public JsonTextTestsBuilder(int seed)
    {
        _random = new Random(seed);
        _values = MakeObject(3);
    }

    public string MakeFile()
    {
        StringBuilder text = new StringBuilder();
        Write(text, _values);
        text.Append(Gap());
        return text.ToString();
    }

    public string MakeChange()
    {
        JsonObject changed = (JsonObject)_values.DeepClone();
        int changes = _random.Next(5);
        for (int i = 0; i < changes; i++)
        {
            Change(changed);
        }

        return changed.ToJsonString();
    }

    private JsonNode? MakeNode(int depth)
    {
        int kind = _random.Next(depth > 0 ? 8 : 5);
        return kind switch
        {
            0 => JsonValue.Create(_random.Next(5)),
            1 => JsonValue.Create(_random.Next(100) / 8.0),
            2 => JsonValue.Create(_random.Next(2) == 0 ? "a, \"b\" // ]" : "Zoë's"),
            3 => JsonValue.Create(_random.Next(2) == 0),
            4 => null,
            5 or 6 => MakeObject(depth - 1),
            _ => MakeArray(depth - 1),
        };
    }

    private JsonObject MakeObject(int depth)
    {
        JsonObject made = new JsonObject();
        int count = _random.Next(5);
        for (int i = 0; i < count; i++)
        {
            made[Name()] = MakeNode(depth);
        }

        return made;
    }

    private JsonArray MakeArray(int depth)
    {
        JsonArray made = new JsonArray();
        int count = _random.Next(6);
        bool rows = _random.Next(2) == 0;
        for (int i = 0; i < count; i++)
        {
            JsonNode? node = MakeNode(depth);
            if (rows)
            {
                JsonObject row = MakeObject(depth);
                row["id"] = i;
                node = row;
            }

            made.Add(node);
        }

        return made;
    }

    private void Change(JsonNode node)
    {
        if (node is JsonArray array)
        {
            ChangeArray(array);
            return;
        }

        JsonObject container = (JsonObject)node;
        List<string> names = container.Select(member => member.Key).ToList();
        string name = names.Count > 0 && _random.Next(4) > 0 ? names[_random.Next(names.Count)] : Name();
        if (container[name] is JsonObject or JsonArray && _random.Next(4) > 0)
        {
            Change(container[name]!);
        }
        else if (_random.Next(3) == 0)
        {
            container.Remove(name);
        }
        else
        {
            container[name] = MakeNode(2);
        }
    }

    private void ChangeArray(JsonArray array)
    {
        int at = _random.Next(array.Count + 1);
        int what = _random.Next(4);
        if (at == array.Count || what == 0)
        {
            array.Insert(at, MakeNode(1));
        }
        else if (what == 1)
        {
            JsonNode? moved = array[at];
            array.RemoveAt(at);
            array.Insert(_random.Next(array.Count + 1), moved);
        }
        else if (what == 2)
        {
            array.RemoveAt(at);
        }
        else if (array[at] is JsonObject or JsonArray)
        {
            Change(array[at]!);
        }
    }

    private void Write(StringBuilder text, JsonNode? node)
    {
        if (node is JsonObject container)
        {
            text.Append('{').Append(Gap());
            WriteItems(text, container.Count, i =>
            {
                KeyValuePair<string, JsonNode?> member = container.ElementAt(i);
                text.Append(JsonValue.Create(member.Key).ToJsonString()).Append(':').Append(Gap());
                Write(text, member.Value);
            });
            text.Append('}');
        }
        else if (node is JsonArray array)
        {
            text.Append('[').Append(Gap());
            WriteItems(text, array.Count, i => Write(text, array[i]));
            text.Append(']');
        }
        else
        {
            text.Append(node is null ? "null" : node.ToJsonString());
        }
    }

    private void WriteItems(StringBuilder text, int count, Action<int> write)
    {
        for (int i = 0; i < count; i++)
        {
            write(i);
            text.Append(Gap());
            if (i < count - 1 || _random.Next(4) == 0)
            {
                text.Append(',').Append(Gap());
            }
        }
    }

    private string Name()
    {
        return "m" + _random.Next(8).ToString(CultureInfo.InvariantCulture);
    }

    private string Gap()
    {
        return _random.Next(2) == 0 ? "" : Gaps[_random.Next(Gaps.Length)];
    }
}
