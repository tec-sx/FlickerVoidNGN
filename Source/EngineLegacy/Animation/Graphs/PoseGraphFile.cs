using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Animation.Timelines;
using FlickerVoid.EngineLegacy.Runtime.Content;
using FlickerVoid.EngineLegacy.Runtime.Data;
using FlickerVoid.EngineLegacy.Runtime.Serialization;

namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>
/// A pose graph file (<c>.fvanim</c>): the skeleton its poses are of, the scopes game code plays clips and blend spaces into, the
/// nodes, each named by <c>$type</c>, the links between them, and the logic above them: parameters with their bindings and state
/// machines. Read with the node types registered in <see cref="DataTypes"/>
/// and compiled for a body by <see cref="PoseGraph.Compile"/>.
/// </summary>
public sealed class PoseGraphFile : ICheckedContent
{
    public const string Extension = ".fvanim";

    [JsonPropertyName(JsonSchemas.SchemaProperty)]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Schema { get; set; }

    /// <summary>The content path of the skeleton file the graph's poses are of.</summary>
    public string Skeleton { get; set; } = "";

    /// <summary>The names game code plays into, such as FullBody and UpperBody.</summary>
    public List<string> Scopes { get; set; } = [];

    public List<GraphNode> Nodes { get; set; } = [];

    public List<GraphLink> Links { get; set; } = [];

    /// <summary>Notes the setup editor shows on the pose graph's canvas; the game ignores them.</summary>
    public List<SetupComment> Comments { get; set; } = [];

    /// <summary>The values the setup's logic and the game set, each with its default and what fills it each frame, if anything.</summary>
    public Dictionary<string, SetupParameter> Parameters { get; set; } = [];

    /// <summary>The state machines, each playing into one of the scopes, by name.</summary>
    public Dictionary<string, SetupMachine> Machines { get; set; } = [];

    /// <summary>The setup's timelines, by name (<c>Use.Door</c>, the dots grouping them).</summary>
    public Dictionary<string, TimelineFile> Timelines { get; set; } = [];

    /// <summary>The motion maps (<c>.fvmotions</c>) the setup editor shows and previews the machines' motions with, the top first; characters play by their own.</summary>
    public List<string> PreviewMotions { get; set; } = [];

    /// <summary>Adds what compiling its timelines refuses, and what in them its nodes can't play, as the content check reports them.</summary>
    public void Check(ICollection<string> problems)
    {
        foreach ((string name, TimelineFile timeline) in Timelines)
        {
            Timeline compiled;
            try
            {
                compiled = Timeline.Compile(name, timeline, Scopes, Nodes);
            }
            catch (InvalidDataException exception)
            {
                problems.Add(exception.Message);
                continue;
            }

            foreach (TimelineProblem problem in compiled.Problems)
            {
                problems.Add(Describe(name, problem));
            }
        }
    }

    /// <summary>A timeline's problem as the content check and the log say it: <c>Timeline Use.Door, lane 2, clip 1: ...</c>.</summary>
    public static string Describe(string timeline, TimelineProblem problem)
    {
        if (problem.Lane < 0)
        {
            return $"Timeline {timeline}: {problem.Text}";
        }

        int lane = problem.Lane + 1;
        int clip = problem.Clip + 1;
        return $"Timeline {timeline}, lane {lane}, clip {clip}: {problem.Text}";
    }

    /// <summary>The graph in the file read as JSON; throws <see cref="InvalidDataException"/> when it can't be read.</summary>
    public static PoseGraphFile Read(string path, JsonObject file, DataTypes types)
    {
        JsonTypeInfo<PoseGraphFile> typeInfo = (JsonTypeInfo<PoseGraphFile>)types.Options.GetTypeInfo(typeof(PoseGraphFile));
        try
        {
            return file.Deserialize(typeInfo) ?? throw new InvalidDataException($"{path} holds no pose graph.");
        }
        catch (Exception exception) when (exception is JsonException or NotSupportedException)
        {
            throw new InvalidDataException($"{path} can't be read: {exception.Message}", exception);
        }
    }

    /// <summary>The graph as the indented JSON of a <c>.fvanim</c> file, each node naming its <c>$type</c>.</summary>
    public static byte[] Write(PoseGraphFile graph, DataTypes types)
    {
        JsonTypeInfo typeInfo = types.Options.GetTypeInfo(typeof(PoseGraphFile));
        using MemoryStream stream = new();
        using (Utf8JsonWriter writer = new(stream, new JsonWriterOptions { Indented = true }))
        {
            JsonSerializer.Serialize(writer, graph, typeInfo);
        }

        stream.WriteByte((byte)'\n');
        return stream.ToArray();
    }
}
