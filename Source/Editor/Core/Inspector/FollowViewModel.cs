using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>Separates a follower's damped position from its optional turn toward or with its target.</summary>
public sealed class FollowViewModel : ObservableObject
{
    private FollowViewModel(EntityFieldViewModel target, VectorFieldViewModel offset, BoolFieldViewModel space,
        NumberFieldViewModel settle, NumberFieldViewModel maxLag, ChoiceFieldViewModel look, VectorFieldViewModel lookOffset,
        NumberFieldViewModel turnSettle, Dictionary<string, FieldViewModel> advanced)
    {
        Target = target;
        Offset = offset;
        InTargetSpace = space;
        Settle = settle;
        MaxLag = maxLag;
        Look = look;
        LookOffset = lookOffset;
        TurnSettle = turnSettle;
        Advanced = new List<FieldViewModel>(advanced.Values);
        Look.PropertyChanged += LookChanged;
    }

    public EntityFieldViewModel Target { get; }
    public VectorFieldViewModel Offset { get; }
    public BoolFieldViewModel InTargetSpace { get; }
    public NumberFieldViewModel Settle { get; }
    public NumberFieldViewModel MaxLag { get; }
    public ChoiceFieldViewModel Look { get; }
    public VectorFieldViewModel LookOffset { get; }
    public NumberFieldViewModel TurnSettle { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }

    public bool ShowsLookOffset
    {
        get { return string.Equals(Look.Value, "target", StringComparison.OrdinalIgnoreCase); }
    }

    public bool ShowsTurnSettle
    {
        get { return ShowsLookOffset || string.Equals(Look.Value, "withTarget", StringComparison.OrdinalIgnoreCase); }
    }

    internal static FollowViewModel? Create(Dictionary<string, FieldViewModel> fields)
    {
        EntityFieldViewModel? target = ComponentViewModel.Take<EntityFieldViewModel>(fields, "target");
        VectorFieldViewModel? offset = ComponentViewModel.Take<VectorFieldViewModel>(fields, "offset", "m");
        BoolFieldViewModel? space = ComponentViewModel.Take<BoolFieldViewModel>(fields, "inTargetSpace");
        NumberFieldViewModel? settle = ComponentViewModel.Take<NumberFieldViewModel>(fields, "settle", "s");
        NumberFieldViewModel? maxLag = ComponentViewModel.Take<NumberFieldViewModel>(fields, "maxLag", "m");
        ChoiceFieldViewModel? look = ComponentViewModel.Take<ChoiceFieldViewModel>(fields, "look");
        VectorFieldViewModel? lookOffset = ComponentViewModel.Take<VectorFieldViewModel>(fields, "lookOffset", "m");
        NumberFieldViewModel? turnSettle = ComponentViewModel.Take<NumberFieldViewModel>(fields, "turnSettle", "s");
        if (target is null || offset is null || space is null || settle is null || maxLag is null || look is null
            || lookOffset is null || turnSettle is null)
        {
            return null;
        }

        return new FollowViewModel(target, offset, space, settle, maxLag, look, lookOffset, turnSettle, fields);
    }

    private void LookChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(ShowsLookOffset));
        OnPropertyChanged(nameof(ShowsTurnSettle));
    }
}
