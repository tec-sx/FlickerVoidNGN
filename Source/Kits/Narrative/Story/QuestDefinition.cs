using System;
using System.Collections.Generic;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Story;

/// <summary>
/// A quest (a <c>.slquest</c> file, its kind known by its extension); its id is the fact that holds its state. It starts by itself
/// as its start conditions pass (empty: only an effect starts it), is completed as its needed objectives are done (a quest with none
/// only by an effect), and fails as its fail conditions pass.
/// </summary>
public sealed class QuestDefinition : Definition
{
    public ConditionSet StartWhen = ConditionSet.Empty;
    public QuestObjective[] Objectives = Array.Empty<QuestObjective>();
    public ConditionSet FailWhen = ConditionSet.Empty;
    public EffectList OnStarted = EffectList.Empty;
    public EffectList OnCompleted = EffectList.Empty;
    public EffectList OnFailed = EffectList.Empty;

    /// <summary>How many objectives the quest needs done; worked out as it is read.</summary>
    [System.Text.Json.Serialization.JsonIgnore]
    public int Needed;

    /// <summary>Keeps the objectives with an id, the fact that says it is done, and counts those needed; one without is told.</summary>
    public override void OnLoaded(DefinitionLibrary library)
    {
        Needed = 0;
        List<QuestObjective> good = new List<QuestObjective>();
        for (int i = 0; i < Objectives.Length; i++)
        {
            QuestObjective objective = Objectives[i];
            if (objective.Id.IsNone)
            {
                library.Tell(this, "the objective '" + objective.Text.Text + "' is left out, as it has no id.");
                continue;
            }

            good.Add(objective);
            if (!objective.Optional)
            {
                Needed++;
            }
        }

        Objectives = good.ToArray();
    }
}
