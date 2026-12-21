using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Animators;
using Straylight.Framework.Reading;

namespace Straylight.Framework.Gameplay.Animation.Tasks;

/// <summary>
/// Sets a parameter of each agent's animator as it enters, which wins over the setup's bindings until cleared, and succeeds:
/// <c>{ "type": "setParameter", "parameter": "Sitting", "value": 1 }</c>; <c>"clear": true</c> clears it instead. An agent with
/// no animator is passed over.
/// </summary>
public sealed class SetParameterTask : BehaviourTask
{
    public const string Name = "setParameter";

    private readonly AnimationManager _animation;

    public string Parameter = "";

    public float Value;

    public bool Clear;

    public SetParameterTask(AnimationManager animation)
    {
        _animation = animation;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        AnimatorTable animators = _animation.Animators;
        for (int i = 0; i < agents.Length; i++)
        {
            Entity agent = agents[i];
            if (!animators.Has(agent))
            {
                continue;
            }

            if (Clear)
            {
                animators.ClearParameter(agent, Parameter);
            }
            else
            {
                animators.SetParameter(agent, Parameter, Value);
            }
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        status.Fill(TaskStatusType.Succeeded);
    }

    internal static SetParameterTask Read(AnimationManager animation, JsonElement data)
    {
        SetParameterTask task = new SetParameterTask(animation);
        FieldReader fields = FieldReader.Silent(data);
        task.Parameter = fields.Text("parameter"u8, "");
        if (task.Parameter.Length == 0)
        {
            throw new InvalidDataException("A setParameter task names its parameter.");
        }

        task.Value = fields.Number("value"u8, 0);
        task.Clear = fields.Switch("clear"u8, false);
        return task;
    }
}
