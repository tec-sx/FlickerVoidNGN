using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;

namespace Straylight.Framework.Behaviour;

/// <summary>Succeeds once the agent has been in the state a time: <c>{ "type": "wait", "seconds": 2 }</c>.</summary>
public sealed class WaitTask : BehaviourTask
{
    public float Seconds;

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        ReadOnlySpan<float> time = context.TimeInState;
        float seconds = Seconds;
        for (int i = 0; i < status.Length; i++)
        {
            if (time[i] >= seconds)
            {
                status[i] = TaskStatusType.Succeeded;
            }
        }
    }

    internal static BehaviourTask Read(JsonElement data)
    {
        WaitTask task = new WaitTask();
        JsonElement seconds;
        if (!data.TryGetProperty("seconds", out seconds) || seconds.ValueKind != JsonValueKind.Number)
        {
            throw new InvalidDataException("A wait task has its seconds.");
        }

        task.Seconds = seconds.GetSingle();
        return task;
    }
}
