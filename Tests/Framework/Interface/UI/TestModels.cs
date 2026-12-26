using Straylight.Framework.Elements.Models;
using Straylight.Framework.Painting.Shapes;

namespace Straylight.Framework.UI.Tests;

/// <summary>What a button of the tests rings.</summary>
public sealed partial class RingModel : ViewModel
{
    public int Rings;

    public bool Throws;

    public void Ring()
    {
        Rings++;
        if (Throws)
        {
            throw new InvalidOperationException("The bell cracked.");
        }
    }
}

/// <summary>What the terminal in the world's tests rings.</summary>
public sealed partial class TerminalModel : ViewModel
{
    public int Rings;

    public string Code { get; set => Set(ref field, value); } = "";

    public void Ring() => Rings++;
}

/// <summary>A name the player writes.</summary>
public sealed partial class NameModel : ViewModel
{
    public int Kept;

    public string Name { get; set => Set(ref field, value); } = "Ale";

    public void Keep() => Kept++;
}

/// <summary>Buttons under each other, each counting its presses.</summary>
public sealed partial class ButtonsModel : ViewModel
{
    public ButtonsModel(int count = 3)
    {
        Buttons = Enumerable.Range(0, count).Select(static _ => new ButtonModel()).ToArray();
    }

    public ButtonModel[] Buttons { get; }

    public int[] Presses => Buttons.Select(static button => button.Presses).ToArray();
}

/// <summary>One of the buttons.</summary>
public sealed partial class ButtonModel : ViewModel
{
    public int Presses;

    public void Press() => Presses++;
}

public sealed partial class BarkModel : ViewModel
{
}

public sealed partial class SpotModel : ViewModel
{
}

public sealed partial class VeilModel : ViewModel
{
}

/// <summary>What the drawing's tests look at.</summary>
public sealed partial class PaintedModel : ViewModel
{
    private PaintColor _corner = new PaintColor(0, 0, 255, 255);
    private bool _isShown = true;
    private object? _picture;

    public PaintColor Corner
    {
        get => _corner;
        set
        {
            _corner = value;
            Changed();
        }
    }

    public bool IsShown
    {
        get => _isShown;
        set => Set(ref _isShown, value);
    }

    public object? Picture
    {
        get => _picture;
        set => Set(ref _picture, value);
    }
}

/// <summary>A stage on the screen, in units of the layout.</summary>
public sealed partial class StagedModel : ViewModel
{
    private bool _isShown = true;
    private float _width;

    public StagedModel(StagePicture stage, float left, float top, float width, float height, PaintColor behind)
    {
        Stage = stage;
        Left = left;
        Top = top;
        _width = width;
        Height = height;
        Behind = behind;
    }

    public StagePicture Stage { get; }

    public float Left { get; }

    public float Top { get; }

    public float Height { get; }

    public PaintColor Behind { get; }

    public float Width
    {
        get => _width;
        set => Set(ref _width, value);
    }

    public bool IsShown
    {
        get => _isShown;
        set => Set(ref _isShown, value);
    }
}
