using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Straylight.Framework.Flow;

/// <summary>
/// A graph as read from its file (<c>.slflow</c>): nodes, each with an id and a type, and links from a node's output to a node.
/// The links are kept sorted by the node they leave, so following an output is a short walk. Read once, run by many.
/// </summary>
public sealed class FlowGraph
{
    private static readonly JsonReaderOptions ReaderOptions = CreateReaderOptions();

    public readonly string Path;
    public readonly FlowNode[] Nodes;

    /// <summary>Sorted by <see cref="FlowLink.From"/>, then by output.</summary>
    public readonly FlowLink[] Links;

    /// <summary>The node a run starts at.</summary>
    public readonly int Start;

    private readonly int[] _firstLink;
    private readonly Dictionary<string, int> _placeOf;

    private FlowGraph(string path, FlowNode[] nodes, Dictionary<string, int> placeOf, FlowLink[] links, int start)
    {
        _placeOf = placeOf;
        Path = path;
        Nodes = nodes;
        Links = links;
        Start = start;
        _firstLink = new int[nodes.Length + 1];
        for (int i = 0; i < links.Length; i++)
        {
            _firstLink[links[i].From + 1]++;
        }

        for (int i = 1; i < _firstLink.Length; i++)
        {
            _firstLink[i] += _firstLink[i - 1];
        }
    }

    /// <summary>The links that leave the node, any output.</summary>
    public ReadOnlySpan<FlowLink> GetLinks(int node)
    {
        int first = _firstLink[node];
        int end = _firstLink[node + 1];
        return new ReadOnlySpan<FlowLink>(Links, first, end - first);
    }

    /// <summary>The node with the id, or that had it once; or null.</summary>
    public FlowNode? Find(string id)
    {
        int place;
        if (_placeOf.TryGetValue(id, out place))
        {
            return Nodes[place];
        }

        return null;
    }

    /// <summary>Reads a graph's text; a broken one, or one naming a node nobody declared, throws <see cref="InvalidDataException"/>.</summary>
    public static FlowGraph Read(ReadOnlySpan<byte> json, string path, FlowNodeTypes types)
    {
        try
        {
            Utf8JsonReader reader = new Utf8JsonReader(json, ReaderOptions);
            JsonElement root = JsonElement.ParseValue(ref reader);
            return Read(root, path, types);
        }
        catch (JsonException exception)
        {
            throw new InvalidDataException(exception.Message, exception);
        }
    }

    private static FlowGraph Read(JsonElement root, string path, FlowNodeTypes types)
    {
        JsonElement list;
        if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("nodes", out list) || list.ValueKind != JsonValueKind.Array)
        {
            throw new InvalidDataException("A flow graph has a list of nodes.");
        }

        int count = list.GetArrayLength();
        if (count == 0)
        {
            throw new InvalidDataException("A flow graph has a node to start at.");
        }

        FlowNode[] nodes = new FlowNode[count];
        string[] typeOf = new string[count];
        Dictionary<string, int> placeOf = new Dictionary<string, int>(StringComparer.Ordinal);
        int start = -1;
        int place = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            string type = ReadText(data, "type", place);
            string id = ReadText(data, "id", place);
            if (!placeOf.TryAdd(id, place))
            {
                throw new InvalidDataException("Two nodes have the id '" + id + "'.");
            }

            FlowNode node = types.Read(type, data);
            node.Index = place;
            node.Id = id;
            nodes[place] = node;
            typeOf[place] = type;
            if (start < 0 && type == "start")
            {
                start = place;
            }

            place++;
        }

        JsonElement startId;
        if (root.TryGetProperty("start", out startId) && startId.ValueKind == JsonValueKind.String)
        {
            start = FindPlace(placeOf, startId.GetString()!);
        }

        if (start < 0)
        {
            start = 0;
        }

        List<FlowLink> links = new List<FlowLink>();
        JsonElement linkList;
        if (root.TryGetProperty("links", out linkList) && linkList.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement link in linkList.EnumerateArray())
            {
                int from = FindPlace(placeOf, ReadText(link, "from", links.Count));
                int to = FindPlace(placeOf, ReadText(link, "to", links.Count));
                int output = ReadOutput(link, typeOf[from], types);
                links.Add(new FlowLink(from, output, to));
            }
        }

        FlowLink[] sorted = links.ToArray();
        Array.Sort(sorted, CompareLinks);
        AddFormerIds(list, placeOf);
        return new FlowGraph(path, nodes, placeOf, sorted, start);
    }

    // "was": ["found"] keeps the saves made before a node was renamed.
    private static void AddFormerIds(JsonElement list, Dictionary<string, int> placeOf)
    {
        int place = 0;
        foreach (JsonElement data in list.EnumerateArray())
        {
            JsonElement was;
            if (data.TryGetProperty("was", out was) && was.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement id in was.EnumerateArray())
                {
                    if (id.ValueKind != JsonValueKind.String || !placeOf.TryAdd(id.GetString()!, place))
                    {
                        throw new InvalidDataException("Entry " + place + " has a former id that is no text or that another node has.");
                    }
                }
            }

            place++;
        }
    }

    private static int ReadOutput(JsonElement link, string type, FlowNodeTypes types)
    {
        JsonElement output;
        if (!link.TryGetProperty("output", out output))
        {
            return 0;
        }

        if (output.ValueKind == JsonValueKind.Number)
        {
            return output.GetInt32();
        }

        string name = output.GetString() ?? string.Empty;
        int found = types.FindOutput(type, name);
        if (found < 0)
        {
            throw new InvalidDataException("A " + type + " node has no output '" + name + "'.");
        }

        return found;
    }

    private static int CompareLinks(FlowLink left, FlowLink right)
    {
        int byNode = left.From.CompareTo(right.From);
        if (byNode != 0)
        {
            return byNode;
        }

        return left.Output.CompareTo(right.Output);
    }

    private static int FindPlace(Dictionary<string, int> placeOf, string id)
    {
        int place;
        if (!placeOf.TryGetValue(id, out place))
        {
            throw new InvalidDataException("No node has the id '" + id + "'.");
        }

        return place;
    }

    private static string ReadText(JsonElement data, string key, int place)
    {
        JsonElement value;
        if (data.ValueKind != JsonValueKind.Object || !data.TryGetProperty(key, out value) || value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException("Entry " + place + " has no " + key + ".");
        }

        return value.GetString()!;
    }

    private static JsonReaderOptions CreateReaderOptions()
    {
        JsonReaderOptions options = new JsonReaderOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
