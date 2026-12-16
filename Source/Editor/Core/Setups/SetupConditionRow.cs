using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups;

/// <summary>A condition of the selected transition, edited in place: a parameter's comparison, a tag, or another kind as its text.</summary>
public sealed partial class SetupConditionRow(SetupTypes types, AnimationCondition condition, Action changed) : ObservableObject
{
    public AnimationCondition Condition { get; } = condition;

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
    public string Text => SetupLabels.Describe(types, Condition);

    /// <summary>The parameter compared; a list letting go of its choice as its items are made again (null) leaves it.</summary>
    public string Parameter
    {
        get => (Condition as ParameterCondition)?.Parameter ?? "";
        set => Change<ParameterCondition>(condition => value is not null && condition.Parameter != value, condition => condition.Parameter = value);
    }

    public CompareType Compare
    {
        get => (Condition as ParameterCondition)?.Compare ?? CompareType.Greater;
        set => Change<ParameterCondition>(condition => condition.Compare != value, condition => condition.Compare = value);
    }

    public float Value
    {
        get => (Condition as ParameterCondition)?.Value ?? 0;
        set => Change<ParameterCondition>(condition => condition.Value != value, condition => condition.Value = value);
    }

    public string Tag
    {
        get => Condition is AnimationTagCondition tagged ? types.GetName(tagged.Tag) : "";
        set => Change<AnimationTagCondition>(condition => value is not null && types.GetName(condition.Tag) != value, condition => condition.Tag = types.GetTag(value));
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
        where T : AnimationCondition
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
