using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Logic;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A parameter of the setup in the Parameters dock: its name, what fills it (<c>C#</c> when game code sets it) and its value.</summary>
public sealed partial class SetupParameterRow(SetupParametersViewModel owner, string name, SetupParameter parameter) : ObservableObject
{
    /// <summary>What the dock shows for a parameter no binding fills, which game code sets.</summary>
    public const string Code = "C#";

    public SetupParameter Parameter { get; } = parameter;

    public string Name
    {
        get => name;
        set
        {
            if (owner.Rename(this, value))
            {
                name = value.Trim();
                OnPropertyChanged();
            }
        }
    }

    public string Source
    {
        get => Parameter.Binding is { From.Length: > 0 } binding ? binding.From : Code;
        set
        {
            string from = value.Trim();
            if (from == Code)
            {
                from = "";
            }

            string current = Parameter.Binding?.From ?? "";
            if (from == current)
            {
                return;
            }

            if (from.Length == 0)
            {
                Parameter.Binding = null;
            }
            else
            {
                Parameter.Binding ??= new ParameterBinding();
                Parameter.Binding.From = from;
            }

            OnPropertyChanged();
            owner.Changed();
        }
    }

    /// <summary>The value it starts at, or the live character's value while it is shown live, which the dock may mock.</summary>
    public float Value
    {
        get => LiveValue ?? Parameter.Default;
        set
        {
            if (LiveValue is not null)
            {
                owner.Mock(this, value);
                return;
            }

            if (Parameter.Default == value)
            {
                return;
            }

            Parameter.Default = value;
            OnPropertyChanged();
            owner.Changed();
        }
    }

    /// <summary>The live character's value, or null when nothing plays live.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(Value), nameof(IsLive))]
    public partial float? LiveValue { get; set; }

    public bool IsLive => LiveValue is not null;

    /// <summary>Whether the dock holds the value against what fills it.</summary>
    [ObservableProperty]
    public partial bool IsMocked { get; set; }
}
