namespace FlickerVoid.EditorLegacy.Core.Flows;

/// <summary>A graph drawn on the endless canvas, as its minimap sees it: the view, and a box for each node.</summary>
public interface ICanvasGraph
{
    FlowCanvasView View { get; }

    /// <summary>A box for each node, in canvas units.</summary>
    IEnumerable<CanvasBox> Boxes { get; }

    /// <summary>Raised when a node is added, removed, moved or selected.</summary>
    event Action? BoxesChanged;
}
