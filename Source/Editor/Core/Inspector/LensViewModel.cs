using System.ComponentModel;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>The active projection and the two clipping planes over the camera's original fields.</summary>
public sealed class LensViewModel : ObservableObject
{
    private readonly ChoiceFieldViewModel _projection;

    private LensViewModel(ChoiceFieldViewModel projection, NumberFieldViewModel fieldOfView, NumberFieldViewModel height,
        NumberFieldViewModel near, NumberFieldViewModel far, Dictionary<string, FieldViewModel> advanced)
    {
        _projection = projection;
        _projection.PropertyChanged += ProjectionChanged;
        FieldOfView = fieldOfView;
        Height = height;
        Near = near;
        Far = far;
        Advanced = new List<FieldViewModel>(advanced.Values);
    }

    public NumberFieldViewModel FieldOfView { get; }
    public NumberFieldViewModel Height { get; }
    public NumberFieldViewModel Near { get; }
    public NumberFieldViewModel Far { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }

    public bool IsPerspective
    {
        get { return !string.Equals(_projection.Value, "orthographic", StringComparison.OrdinalIgnoreCase); }
    }

    public int ProjectionIndex
    {
        get { return IsPerspective ? 0 : 1; }
        set
        {
            if (value < 0 || value > 1 || value == ProjectionIndex)
            {
                return;
            }

            _projection.Value = value == 0 ? "perspective" : "orthographic";
        }
    }

    public string Summary
    {
        get
        {
            NumberFieldViewModel active = IsPerspective ? FieldOfView : Height;
            string amount = active.Value.ToString("0.###", CultureInfo.InvariantCulture);
            return amount + active.Unit;
        }
    }

    internal static LensViewModel? Create(Dictionary<string, FieldViewModel> fields)
    {
        ChoiceFieldViewModel? projection = ComponentViewModel.Take<ChoiceFieldViewModel>(fields, "projection");
        NumberFieldViewModel? fieldOfView = ComponentViewModel.Take<NumberFieldViewModel>(fields, "fieldOfView", "°");
        NumberFieldViewModel? height = ComponentViewModel.Take<NumberFieldViewModel>(fields, "height", "m");
        NumberFieldViewModel? near = ComponentViewModel.Take<NumberFieldViewModel>(fields, "near", "m");
        NumberFieldViewModel? far = ComponentViewModel.Take<NumberFieldViewModel>(fields, "far", "m");
        if (projection is null || fieldOfView is null || height is null || near is null || far is null)
        {
            return null;
        }

        return new LensViewModel(projection, fieldOfView, height, near, far, fields);
    }

    private void ProjectionChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(IsPerspective));
        OnPropertyChanged(nameof(ProjectionIndex));
    }
}
