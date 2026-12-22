using System;
using System.IO;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;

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

    internal static BehaviourTask Read(FieldReader fields)
    {
        WaitTask task = new WaitTask();
        task.Seconds = fields.Number("seconds"u8, -1, 0, FieldReader.MostNumber);
        if (task.Seconds < 0)
        {
            fields.Tell("seconds"u8, "is left out.");
        }

        return task;
    }
}
