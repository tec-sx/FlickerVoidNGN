using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Buildings;

namespace FlickerVoid.EditorLegacy.Buildings;

/// <summary>A plan label placed over the viewport: where it stands in the view's own units, what it says and how it looks; moved in place as the camera moves.</summary>
public sealed partial class PlanLabelView(double x, double y, string title, string detail, PlanLabelKind kind) : ObservableObject
{
    /// <summary>The size of the box each label is centred in, so it stands centred on its point.</summary>
    public const double BoxWidth = 320;

    public const double BoxHeight = 80;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Left))]
    private double _x = x;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Top))]
    private double _y = y;

    [ObservableProperty]
    private string _title = title;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasDetail))]
    private string _detail = detail;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsRoom), nameof(IsTag), nameof(IsDrag), nameof(IsCut))]
    private PlanLabelKind _kind = kind;

    public double Left => X - (BoxWidth / 2);

    public double Top => Y - (BoxHeight / 2);

    public bool IsRoom => Kind == PlanLabelKind.Room;

    public bool IsTag => Kind != PlanLabelKind.Room;

    public bool IsDrag => Kind == PlanLabelKind.Drag;

    /// <summary>Whether it names a cut about to be made, shown in the cut's red.</summary>
    public bool IsCut => Kind == PlanLabelKind.Cut;

    public bool HasDetail => Detail.Length > 0;

    /// <summary>The icon before the title, or none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasIcon))]
    private Avalonia.Media.Geometry? _icon;

    public bool HasIcon => Icon is not null;
}
