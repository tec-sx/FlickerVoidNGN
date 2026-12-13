namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>What game code plays into one of the graph's scopes, cross-faded from what played before; the rest pose while nothing plays.</summary>
public sealed class ScopeNode : PoseNode
{
    public string Scope { get; set; } = "";

    protected override IReadOnlyList<GraphPin> Pins => [];

    protected internal override object? Compile(GraphCompileContext context) => context.FindScope(Scope);

    protected internal override void Evaluate(NodeContext context)
    {
        int scope = context.Data<int>();
        context.Instance.SampleScope(scope, context.Output, context.Need);
    }

    protected internal override void Report(NodeContext context, NodeReport report)
    {
        int index = context.Data<int>();
        ref readonly ScopeState scope = ref context.Instance.GetScope(index);
        if (scope.Current is null)
        {
            report.Summary = "rest";
            return;
        }

        report.Add("Time", ReportText.Seconds(scope.CurrentState.Time));
        if (scope.Fade > 0 && scope.Faded < scope.Fade)
        {
            report.Add("Fade", ReportText.Amount(scope.Faded / scope.Fade));
        }
    }
}
