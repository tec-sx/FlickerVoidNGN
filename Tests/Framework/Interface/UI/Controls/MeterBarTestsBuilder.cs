using System;
using Straylight.Framework.Interface.UI.Controls;
using Straylight.Framework.Interface.UI.Tests.Drawing;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Controls;

/// <summary>
/// Meter bars drawn over a game's main view of 64 by 64 on the GPU, each 64 wide: a whole one at the top and one in four segments
/// with gaps of 4 under it, red over blue, half full; and a standing one 16 wide at the left of the bottom half.
/// </summary>
public sealed class MeterBarTestsBuilder : IDisposable
{
    private const string Xaml = "<Grid " + ControlView.Namespaces + ">"
        + "<ui:MeterBar x:Name=\"First\" Height=\"8\" VerticalAlignment=\"Top\" Value=\"{Binding Value}\" Fill=\"#FFFF0000\" Background=\"#FF0000FF\" />"
        + "<ui:MeterBar Height=\"8\" VerticalAlignment=\"Top\" Margin=\"0,16,0,0\" Value=\"0.5\" Segments=\"4\" Gap=\"4\" Fill=\"#FFFF0000\" Background=\"#FF0000FF\" />"
        + "<ui:MeterBar Width=\"16\" Height=\"32\" HorizontalAlignment=\"Left\" VerticalAlignment=\"Bottom\" Orientation=\"Vertical\" Value=\"0.25\" Fill=\"#FFFF0000\" Background=\"#FF0000FF\" />"
        + "</Grid>";

    private readonly UIPassTestsBuilder _drawing = new UIPassTestsBuilder();
    private uint[] _pixels = Array.Empty<uint>();

    public MeterModel Model { get; } = new MeterModel();

    public void Build()
    {
        _drawing.Build();
        View view = _drawing.Show(Xaml, Model);
        First = UIManagerTestsBuilder.Find<MeterBar>(view, "First");
        Draw();
    }

    /// <summary>The whole bar.</summary>
    public MeterBar First { get; private set; } = null!;

    /// <summary>Frames in each of which the bar's value goes on a little.</summary>
    public void Move(MeterBar bar, int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            bar.Value = (i % 97) / 97f;
            _drawing.Run(1);
        }
    }

    public void Draw()
    {
        _drawing.Run(2);
        _pixels = _drawing.ReadView();
    }

    public uint At(int x, int y)
    {
        return _pixels[(y * UIPassTestsBuilder.Size) + x];
    }

    public static bool IsRed(uint pixel)
    {
        return UIPassTestsBuilder.Red(pixel) > 240 && UIPassTestsBuilder.Blue(pixel) < 16;
    }

    public static bool IsBlue(uint pixel)
    {
        return UIPassTestsBuilder.Blue(pixel) > 240 && UIPassTestsBuilder.Red(pixel) < 16;
    }

    public void Dispose()
    {
        _drawing.Dispose();
    }
}

/// <summary>The whole bar's value, which tells its bindings as it changes.</summary>
public sealed class MeterModel : System.ComponentModel.INotifyPropertyChanged
{
    private float _value = 0.5f;

    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged;

    public float Value
    {
        get
        {
            return _value;
        }
        set
        {
            _value = value;
            PropertyChanged?.Invoke(this, new System.ComponentModel.PropertyChangedEventArgs(nameof(Value)));
        }
    }
}
