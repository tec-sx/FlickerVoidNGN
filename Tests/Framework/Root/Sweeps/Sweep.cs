using System.Text.Json;
using System.Text.Json.Nodes;

namespace Straylight.Framework.Tests.Sweeps;

/// <summary>
/// Sweeps wrong values through what reads a sample: every field of the sample (inside objects too, and the first item of a list of
/// objects) is given each of the 18 wrong values in turn, is taken out once and misspelled once, and each case is run anew under a
/// watchdog, counting what threw, hung, was told and passed without a word. Every level's tests use it with their own files and rows (GI63).
/// </summary>
public static class Sweep
{
    /// <summary>The wrong values: other kinds, extreme and odd numbers, empty and odd texts and lists.</summary>
    public static readonly string[] WrongValues = new string[]
    {
        "\"x\"", "\"\"", "true", "[]", "[1, 2]", "[\"x\", 1, 2]", "{}", "{ \"a\": 1 }",
        "-1", "0", "0.5", "1.5", "1e30", "-1e30", "1e60", "1e-30", "2147483648", "-2147483649",
    };

    /// <summary>The value of a case whose field is there under a name nothing reads.</summary>
    public const string Misspelled = "(misspelled)";

    private const string TakenOut = "(taken out)";

    /// <summary>The cases of a sample: each field with each wrong value, taken out, and misspelled, which is to be told as a wrong kind is.</summary>
    public static List<SweepCase> Cases(string sample)
    {
        JsonNode root = JsonNode.Parse(sample)!;
        List<string> paths = new List<string>();
        AddPaths(root, "", paths);
        List<SweepCase> cases = new List<SweepCase>();
        foreach (string path in paths)
        {
            JsonValueKind kind = Find(root, path)!.GetValueKind();
            foreach (string value in WrongValues)
            {
                JsonNode changed = root.DeepClone();
                JsonNode wrong = JsonNode.Parse(value)!;
                Set(changed, path, wrong);
                bool wrongKind = !SameKind(kind, wrong.GetValueKind());
                cases.Add(new SweepCase(path, value, changed.ToJsonString(), wrongKind));
            }

            JsonNode without = root.DeepClone();
            Remove(without, path);
            cases.Add(new SweepCase(path, TakenOut, without.ToJsonString(), false));
            if (char.IsLetter(path[path.LastIndexOf('.') + 1]))
            {
                JsonNode value = Find(root, path)!.DeepClone();
                Set(without, path + "x", value);
                cases.Add(new SweepCase(path, Misspelled, without.ToJsonString(), true));
            }
        }

        return cases;
    }

    /// <summary>
    /// Runs every case of the sample through <paramref name="run"/>, which reads it anew (a new game, a new reader) and answers whether
    /// anything was told; a case that runs past the watchdog is counted as hung and left behind.
    /// </summary>
    public static SweepResult Run(string sample, Func<SweepCase, bool> run, TimeSpan watchdog)
    {
        SweepResult result = new SweepResult();
        foreach (SweepCase item in Cases(sample))
        {
            result.Cases++;
            // A thread of its own, so a case left hung never holds up the next one's start.
            Task<bool> task = Task.Factory.StartNew(() => run(item), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            bool finished;
            try
            {
                finished = task.Wait(watchdog);
            }
            catch (AggregateException exception)
            {
                result.Thrown.Add(item + ": " + exception.InnerException!.GetType().Name + " " + exception.InnerException.Message);
                continue;
            }

            if (!finished)
            {
                result.Hung.Add(item.ToString());
                continue;
            }

            if (task.Result)
            {
                result.Told++;
            }
            else
            {
                result.Silent++;
                if (item.WrongKind)
                {
                    result.SilentWrongKinds.Add(item + " (silent)");
                }
            }
        }

        return result;
    }

    private static void AddPaths(JsonNode node, string prefix, List<string> paths)
    {
        if (node is JsonObject obj)
        {
            foreach (KeyValuePair<string, JsonNode?> property in obj)
            {
                string path = prefix.Length == 0 ? property.Key : prefix + "." + property.Key;
                if (property.Value is null)
                {
                    continue;
                }

                paths.Add(path);
                AddPaths(property.Value, path, paths);
            }
        }
        else if (node is JsonArray array && array.Count > 0 && array[0] is JsonObject)
        {
            AddPaths(array[0]!, prefix + ".0", paths);
        }
    }

    private static JsonNode? Find(JsonNode root, string path)
    {
        JsonNode? node = root;
        foreach (string part in path.Split('.'))
        {
            node = Step(node!, part);
        }

        return node;
    }

    private static JsonNode? Step(JsonNode node, string part)
    {
        if (node is JsonArray array)
        {
            return array[int.Parse(part)];
        }

        return node[part];
    }

    private static void Set(JsonNode root, string path, JsonNode value)
    {
        int dot = path.LastIndexOf('.');
        JsonNode parent = dot < 0 ? root : Find(root, path.Substring(0, dot))!;
        string last = path.Substring(dot + 1);
        if (parent is JsonArray array)
        {
            array[int.Parse(last)] = value;
            return;
        }

        parent[last] = value;
    }

    private static void Remove(JsonNode root, string path)
    {
        int dot = path.LastIndexOf('.');
        JsonNode parent = dot < 0 ? root : Find(root, path.Substring(0, dot))!;
        string last = path.Substring(dot + 1);
        if (parent is JsonArray array)
        {
            array.RemoveAt(int.Parse(last));
            return;
        }

        parent.AsObject().Remove(last);
    }

    private static bool SameKind(JsonValueKind sample, JsonValueKind value)
    {
        if (sample == JsonValueKind.True || sample == JsonValueKind.False)
        {
            return value == JsonValueKind.True || value == JsonValueKind.False;
        }

        return sample == value;
    }
}
