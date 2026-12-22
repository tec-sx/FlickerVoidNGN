using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>The registered transition choices with timing only for transitions that use it.</summary>
public sealed class StartCameraViewModel : ObservableObject
{
    private StartCameraViewModel(ChoiceFieldViewModel transition, NumberFieldViewModel seconds, Dictionary<string, FieldViewModel> fields)
    {
        Transition = transition;
        Seconds = seconds;
        InSeconds = ComponentViewModel.Take<NumberFieldViewModel>(fields, "transition.inSeconds", "s");
        Color = ComponentViewModel.Take<ColorFieldViewModel>(fields, "transition.color");
        Ease = ComponentViewModel.Take<FieldViewModel>(fields, "transition.ease");
        Advanced = new List<FieldViewModel>(fields.Values);
        Transition.PropertyChanged += TransitionChanged;
    }

    public ChoiceFieldViewModel Transition { get; }
    public NumberFieldViewModel Seconds { get; }
    public NumberFieldViewModel? InSeconds { get; }
    public ColorFieldViewModel? Color { get; }
    public FieldViewModel? Ease { get; }
    public IReadOnlyList<FieldViewModel> Advanced { get; }

    public bool HasDuration
    {
        get { return Transition.Value == "blend" || Transition.Value == "fade" || Transition.Value == "dissolve"; }
    }

    public bool IsFade
    {
        get { return Transition.Value == "fade"; }
    }

    public bool UsesEase
    {
        get { return HasDuration && !IsFade; }
    }

    public string Summary
    {
        get { return DisplayNames.FromIdentifier(Transition.Value ?? "cut"); }
    }

    internal static StartCameraViewModel? Create(Dictionary<string, FieldViewModel> fields)
    {
        ChoiceFieldViewModel? type = ComponentViewModel.Take<ChoiceFieldViewModel>(fields, "transition.type");
        NumberFieldViewModel? seconds = ComponentViewModel.Take<NumberFieldViewModel>(fields, "transition.seconds", "s");
        if (type is null || seconds is null)
        {
            return null;
        }

        return new StartCameraViewModel(type, seconds, fields);
    }

    private void TransitionChanged(object? sender, PropertyChangedEventArgs change)
    {
        OnPropertyChanged(nameof(HasDuration));
        OnPropertyChanged(nameof(IsFade));
        OnPropertyChanged(nameof(UsesEase));
        OnPropertyChanged(nameof(Summary));
    }
}
