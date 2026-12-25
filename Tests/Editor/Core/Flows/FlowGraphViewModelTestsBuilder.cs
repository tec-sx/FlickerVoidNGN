using System;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Flows;
using Straylight.Framework.Flow;
using Straylight.Framework.Reading;

namespace Straylight.Editor.Core.Tests.Flows;

/// <summary>
/// Builds the canvas of a graph written as JSON, with the kinds of node the Framework's root declares and a game's <c>ring</c>,
/// counting the edits it reports.
/// </summary>
internal sealed class FlowGraphViewModelTestsBuilder
{
    private readonly FlowNodeTypes _types = CreateTypes();

    public JsonObject File { get; private set; } = new JsonObject();

    public int Edits { get; private set; }

    public FlowGraphViewModel Build(string json)
    {
        JsonNode? parsed = JsonNode.Parse(json);
        File = parsed!.AsObject();
        return new FlowGraphViewModel("Test", File, _types, CountEdit);
    }

    private void CountEdit()
    {
        Edits++;
    }

    private static FlowNodeTypes CreateTypes()
    {
        FlowNodeTypes types = new FlowNodeTypes();
        types.Register("start", ReadNothing);
        types.Register("end", ReadNothing);
        types.Register("wait", ReadNothing);
        types.Register("waitFor", ReadNothing);
        types.Register("branch", ReadNothing, new string[] { "true", "false" });
        types.Register("applyEffects", ReadNothing);
        types.Register("ring", ReadNothing);
        types.SetStart("wait", "{ \"seconds\": 1 }");
        return types;
    }

    private static FlowNode ReadNothing(FieldReader fields)
    {
        throw new InvalidOperationException("The editor never reads a node.");
    }
}
