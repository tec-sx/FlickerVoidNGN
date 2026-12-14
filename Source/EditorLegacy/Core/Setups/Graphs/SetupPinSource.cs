using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Core.Inspector;

namespace FlickerVoid.EditorLegacy.Core.Setups.Graphs;

/// <summary>
/// What feeds a value pin of the node selected on the Pose graph view: its own constant, set in <see cref="Field"/>, a parameter
/// (wired through a parameter node, found or added), or the node it is wired from.
/// </summary>
public sealed partial class SetupPinSource(string name, IReadOnlyList<string> choices, string source, FieldViewModel? field, Action<string> choose) : ObservableObject
{
    public const string Constant = "Constant";

    private string _source = source;

    public string Name { get; } = name;

    /// <summary><see cref="Constant"/>, then the setup's parameters, then the node it is wired from when that is no parameter.</summary>
    public IReadOnlyList<string> Choices { get; } = choices;

    /// <summary>The pin's own value while unwired; null when the node keeps none.</summary>
    public FieldViewModel? Field { get; } = field;

    public bool IsConstant => _source == Constant;

    public string Source
    {
        get => _source;
        set
        {
            if (_source != value && value is not null)
            {
                _source = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(IsConstant));
                choose(value);
            }
        }
    }
}
