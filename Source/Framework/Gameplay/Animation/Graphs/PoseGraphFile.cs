using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>
/// A pose graph file (<c>.slanim</c>): the skeleton its poses are of, the scopes game code plays clips and blend spaces into, the
/// nodes, each named by <c>type</c>, the links between them, and the logic above them: parameters with their bindings, state
/// machines and timelines. Read with the kinds of node <see cref="AnimationTypes"/> knows and compiled for a body by
/// <see cref="PoseGraph.Compile"/>.
/// </summary>
public sealed class PoseGraphFile : IAnimationData
{
    public const string Extension = ".slanim";

    /// <summary>The content path of the skeleton file the graph's poses are of.</summary>
    public string Skeleton = "";

    /// <summary>The names game code plays into, such as FullBody and UpperBody.</summary>
    public List<string> Scopes = new List<string>();

    public List<GraphNode> Nodes = new List<GraphNode>();

    public List<GraphLink> Links = new List<GraphLink>();

    /// <summary>The values the setup's logic and the game set, each with its default and what fills it each frame, if anything.</summary>
    public Dictionary<string, SetupParameter> Parameters = new Dictionary<string, SetupParameter>();

    /// <summary>The state machines, each playing into one of the scopes, by name.</summary>
    public Dictionary<string, SetupMachine> Machines = new Dictionary<string, SetupMachine>();

    /// <summary>The setup's timelines, by name (<c>Use.Door</c>, the dots grouping them).</summary>
    public Dictionary<string, TimelineFile> Timelines = new Dictionary<string, TimelineFile>();

    /// <summary>Notes a tool shows on the graph's canvas; the game ignores them.</summary>
    public List<SetupComment> Comments = new List<SetupComment>();

    /// <summary>The motion maps a tool previews the setup with; the game ignores them.</summary>
    public List<string> PreviewMotions = new List<string>();

    /// <summary>Adds what compiling its timelines refuses, and what in them its nodes can't play, as the library reports them.</summary>
    public void Check(ICollection<string> problems)
    {
        foreach (KeyValuePair<string, TimelineFile> pair in Timelines)
        {
            string name = pair.Key;
            TimelineFile timeline = pair.Value;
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

    /// <summary>A timeline's problem as the log says it: <c>Timeline Use.Door, lane 2, clip 1: ...</c>.</summary>
    public static string Describe(string timeline, TimelineProblem problem)
    {
        if (problem.Lane < 0)
        {
            return "Timeline " + timeline + ": " + problem.Text;
        }

        int lane = problem.Lane + 1;
        int clip = problem.Clip + 1;
        return "Timeline " + timeline + ", lane " + lane + ", clip " + clip + ": " + problem.Text;
    }

    /// <summary>The setup in the file: a file that is not JSON throws <see cref="InvalidDataException"/>; what in it can't be read is the reader's problems.</summary>
    public static PoseGraphFile Read(Stream file, AnimationReader reader)
    {
        return reader.ReadFile<PoseGraphFile>(file);
    }

    /// <summary>Fills the fields the data names, keeping the defaults of those it leaves out.</summary>
    public void Read(JsonElement data, AnimationReader reader)
    {
        Skeleton = reader.ReadString(data, "skeleton", Skeleton);
        Scopes = reader.ReadStringList(data, "scopes", Scopes);
        Nodes = reader.ReadNodes(data, "nodes", Nodes);
        Links = reader.ReadObjects(data, "links", Links);
        Parameters = reader.ReadObjectMap(data, "parameters", Parameters);
        Machines = reader.ReadObjectMap(data, "machines", Machines);
        Timelines = reader.ReadObjectMap(data, "timelines", Timelines);
        Comments = reader.ReadObjects(data, "comments", Comments);
        PreviewMotions = reader.ReadStringList(data, "previewMotions", PreviewMotions);
    }
}
