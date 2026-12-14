using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EngineLegacy.Animation.Logic;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EditorLegacy.Core.Setups;

/// <summary>A condition of the selected transition, edited in place: a parameter's comparison, a tag, or another kind as its text.</summary>
public sealed partial class SetupConditionRow(Condition condition, Action changed) : ObservableObject
{
    public Condition Condition { get; } = condition;

    public SetupConditionKind? Kind => Condition switch
    {
        ParameterCondition => SetupConditionKind.Parameter,
        AnimationTagCondition => SetupConditionKind.Tag,
        StateDoneCondition => SetupConditionKind.Done,
        _ => null,
    };

    public bool IsParameter => Condition is ParameterCondition;

    public bool IsTag => Condition is AnimationTagCondition;

    /// <summary>The condition as the arrow's label says it.</summary>
    public string Text => SetupLabels.Describe(Condition);

    /// <summary>The parameter compared; a list letting go of its choice as its items are made again (null) leaves it.</summary>
    public string Parameter
    {
        get => (Condition as ParameterCondition)?.Parameter ?? "";
        set => Change<ParameterCondition>(condition => value is not null && condition.Parameter != value, condition => condition.Parameter = value);
    }

    public Compare Compare
    {
        get => (Condition as ParameterCondition)?.Compare ?? Compare.Greater;
        set => Change<ParameterCondition>(condition => condition.Compare != value, condition => condition.Compare = value);
    }

    public float Value
    {
        get => (Condition as ParameterCondition)?.Value ?? 0;
        set => Change<ParameterCondition>(condition => condition.Value != value, condition => condition.Value = value);
    }

    public string Tag
    {
        get => (Condition as AnimationTagCondition)?.Tag.ToString() ?? "";
        set => Change<AnimationTagCondition>(condition => value is not null && condition.Tag.ToString() != value, condition => condition.Tag = new Tag(value));
    }

    public bool Invert
    {
        get => Condition.Invert;
        set
        {
            if (Condition.Invert == value)
            {
                return;
            }

            Condition.Invert = value;
            Changed();
        }
    }

    private void Change<T>(Func<T, bool> differs, Action<T> apply)
        where T : Condition
    {
        if (Condition is not T typed || !differs(typed))
        {
            return;
        }

        apply(typed);
        Changed();
    }

    private void Changed()
    {
        OnPropertyChanged(string.Empty);
        changed();
    }
}
