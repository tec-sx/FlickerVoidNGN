namespace Straylight.Framework.Gameplay.Animation.Graphs;

/// <summary>A pose graph node whose output is one number, worked out every frame before the poses, inputs first.</summary>
public abstract class ValueNode : GraphNode
{
    private protected sealed override PinKind Kind
    {
        get
        {
            return PinKind.Value;
        }
    }

    protected internal abstract float Evaluate(NodeContext context);

}
