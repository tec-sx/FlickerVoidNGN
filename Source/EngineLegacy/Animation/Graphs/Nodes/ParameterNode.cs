namespace FlickerVoid.EngineLegacy.Animation.Graphs.Nodes;

/// <summary>A value game code sets on the character by name, such as its speed; it starts at its default.</summary>
public sealed class ParameterNode : ValueNode
{
    public string Name { get; set; } = "";

    public float Default { get; set; }

    protected override IReadOnlyList<GraphPin> Pins => [];

    protected internal override object? Compile(GraphCompileContext context) => context.AddParameter(Name, Default);

    protected internal override float Evaluate(NodeContext context)
    {
        int slot = context.Data<int>();
        return context.Parameter(slot);
    }
}
