using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Reading;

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
        FieldReader graph = FieldReader.ForRule(root, "A flow graph");
        JsonElement list;
        if (!graph.TryGetList("nodes"u8, out list))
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
            FieldReader fields = graph.Over(data, "Node " + place);
            string type = ReadText(fields, "type"u8);
            string id = ReadText(fields, "id"u8);
            if (!placeOf.TryAdd(id, place))
            {
                throw new InvalidDataException("Two nodes have the id '" + id + "'.");
            }

            fields.Skip("x"u8);
            fields.Skip("y"u8);
            fields = graph.Over(data, "The " + type + " node '" + id + "'");
            FlowNode node = types.Read(type, fields);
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

        string? startId = graph.Text("start"u8);
        if (startId is not null)
        {
            start = FindPlace(placeOf, startId);
        }

        if (start < 0)
        {
            start = 0;
        }

        List<FlowLink> links = new List<FlowLink>();
        JsonElement linkList;
        if (graph.TryGetList("links"u8, out linkList))
        {
            foreach (JsonElement data in linkList.EnumerateArray())
            {
                FieldReader link = graph.Over(data, "Link " + links.Count);
                string fromId = ReadText(link, "from"u8);
                string toId = ReadText(link, "to"u8);
                int from = FindPlace(placeOf, fromId);
                int to = FindPlace(placeOf, toId);
                int output = ReadOutput(link, typeOf[from], types);
                links.Add(new FlowLink(from, output, to));
            }
        }

        FlowLink[] sorted = links.ToArray();
        Array.Sort(sorted, CompareLinks);
        AddFormerIds(graph, list, placeOf);
        graph.TellUnread();
        return new FlowGraph(path, nodes, placeOf, sorted, start);
    }

    // "was": ["found"] keeps the saves made before a node was renamed.
    private static void AddFormerIds(FieldReader graph, JsonElement list, Dictionary<string, int> placeOf)
    {
        int place = 0;
        List<string> was = new List<string>();
        foreach (JsonElement data in list.EnumerateArray())
        {
            FieldReader fields = graph.Over(data, "Node " + place);
            was.Clear();
            fields.Texts("was"u8, was);
            for (int i = 0; i < was.Count; i++)
            {
                if (!placeOf.TryAdd(was[i], place))
                {
                    fields.Tell("was"u8, "names '" + was[i] + "', which another node has.");
                }
            }

            place++;
        }
    }

    private static int ReadOutput(FieldReader link, string type, FlowNodeTypes types)
    {
        JsonElement output;
        if (!link.TryGet("output"u8, out output))
        {
            return 0;
        }

        if (output.ValueKind == JsonValueKind.Number)
        {
            return link.Int("output"u8, 0, 0, int.MaxValue);
        }

        string name = link.Text("output"u8, string.Empty);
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

    private static string ReadText(FieldReader fields, ReadOnlySpan<byte> name)
    {
        string? text = fields.Text(name);
        if (text is null)
        {
            fields.Tell(name, "is left out.");
            return string.Empty;
        }

        return text;
    }

    private static JsonReaderOptions CreateReaderOptions()
    {
        JsonReaderOptions options = new JsonReaderOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        return options;
    }
}
