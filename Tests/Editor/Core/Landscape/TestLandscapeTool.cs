using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Tests.Landscape;

/// <summary>A tool another system would add, which writes down what the mode asks of it.</summary>
internal sealed class TestLandscapeTool : LandscapeTool
{
    private readonly string _name;
    private readonly KeyChord _key;

    public TestLandscapeTool(string name, KeyChord key)
    {
        _name = name;
        _key = key;
    }

    public List<string> Calls { get; } = new List<string>();

    public override string Id
    {
        get { return "Test." + _name; }
    }

    public override string Name
    {
        get { return _name; }
    }

    public override string Icon
    {
        get { return nameof(LucideIcons.Droplet); }
    }

    public override bool UsesBrush
    {
        get { return true; }
    }

    public override KeyChord DefaultKey
    {
        get { return _key; }
    }

    public override void Chosen(LandscapeMode mode)
    {
        Calls.Add("chosen");
    }

    public override void Left()
    {
        Calls.Add("left");
    }

    public override void PointerPressed(in ToolBrush brush)
    {
        Calls.Add("pressed");
    }

    public override void PointerReleased(in ToolBrush brush)
    {
        Calls.Add("released");
    }

    public override bool Cancel()
    {
        Calls.Add("cancelled");
        return false;
    }
}
