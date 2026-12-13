namespace FlickerVoid.EngineLegacy.Animation.Graphs;

/// <summary>A pose graph node whose output is one number, worked out every frame before the poses, inputs first.</summary>
public abstract class ValueNode : GraphNode
{
    private protected sealed override PinKind Kind => PinKind.Value;

    protected internal abstract float Evaluate(NodeContext context);

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        report.Summary = ReportText.Number(report.Value);
    }
}
