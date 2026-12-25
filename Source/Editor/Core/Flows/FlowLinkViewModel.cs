using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Flows;

/// <summary>A wire on the graph canvas from an output pin to an input pin, following its nodes as they move.</summary>
public sealed class FlowLinkViewModel : ObservableObject
{
    /// <param name="link">The link's object in the file: <c>from</c>, <c>to</c> and the <c>output</c> it leaves by.</param>
    public FlowLinkViewModel(JsonObject link, FlowPinViewModel output, FlowPinViewModel input)
    {
        Link = link;
        Output = output;
        Input = input;
    }

    public JsonObject Link { get; }

    public FlowPinViewModel Output { get; }

    public FlowPinViewModel Input { get; }

    public FlowPoint Start
    {
        get { return Output.Point; }
    }

    public FlowPoint End
    {
        get { return Input.Point; }
    }

    public bool Touches(FlowNodeViewModel node)
    {
        return Output.Node == node || Input.Node == node;
    }

    internal void Refresh()
    {
        OnPropertyChanged(nameof(Start));
        OnPropertyChanged(nameof(End));
    }
}
