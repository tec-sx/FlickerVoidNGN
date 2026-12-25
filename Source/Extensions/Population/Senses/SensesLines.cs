using System;
using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Debugging;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Perception;

namespace Straylight.Extensions.Senses;

/// <summary>
/// What the senses draw in the debug lines: each perceiver's view, focus, near and hearing rings, a line towards each it has in mind,
/// as long as the level is high and in the stage's colour, and a cross where it last knew one it senses no more.
/// </summary>
internal static class SensesLines
{
    private const uint Eyes = 0xFFB0B0B0;
    private const uint Focus = 0xFFFFFFFF;
    private const uint Ears = 0xFFC08040;
    private const uint Unnoticed = 0xFF808080;
    private const uint Curious = 0xFF40E0FF;
    private const uint Suspicious = 0xFF2080FF;
    private const uint Sure = 0xFF3030FF;
    private const float CrossSize = 0.25f;

    // Just over the ground, not to be hidden in it.
    private const float Lift = 0.05f;

    public static void Draw(Game game, AwarenessTable awareness)
    {
        DebugLines lines = game.Lines;
        PerceptionTable perception = game.Navigation.Perception;
        ReadOnlySpan<Entity> perceivers = awareness.Entities;
        for (int row = 0; row < perceivers.Length; row++)
        {
            Entity perceiver = perceivers[row];
            if (!perception.IsPerceiver(perceiver))
            {
                continue;
            }

            PerceiverDescription eyes = perception.GetPerceiver(perceiver);
            ref readonly PerceiverRow senses = ref awareness.GetRow(row);
            Vector3 place = game.Transforms.GetWorldPosition(perceiver) + new Vector3(0, Lift, 0);
            Vector3 forward = Vector3.Transform(Vector3.UnitZ, game.Transforms.GetWorldRotation(perceiver));
            float heading = MathF.Atan2(forward.X, forward.Z);
            AddWedge(lines, place, eyes.SightRange, heading, eyes.SightAngle, Eyes);
            AddWedge(lines, place, eyes.SightRange, heading, MathF.Min(senses.Description.FocusAngle, eyes.SightAngle), Focus);
            lines.AddCircle(place, eyes.NearRange, Eyes);
            lines.AddCircle(place, eyes.HearingRange * (1 - senses.Floor) * senses.HearingAcuity, Ears);
            AddRecords(lines, place + new Vector3(0, eyes.EyeHeight, 0), awareness.RecordsOf(row));
        }
    }

    private static void AddRecords(DebugLines lines, Vector3 from, ReadOnlySpan<AwarenessRecord> records)
    {
        for (int i = 0; i < records.Length; i++)
        {
            ref readonly AwarenessRecord record = ref records[i];
            uint color = ColorOf(record.Stage);
            Vector3 reached = Vector3.Lerp(from, record.Point, record.Level);
            lines.AddLine(from, reached, color);
            if (!record.IsSensed)
            {
                Vector3 one = new Vector3(CrossSize, 0, CrossSize);
                Vector3 other = new Vector3(CrossSize, 0, -CrossSize);
                lines.AddLine(record.Point - one, record.Point + one, color);
                lines.AddLine(record.Point - other, record.Point + other, color);
            }
        }
    }

    private static void AddWedge(DebugLines lines, Vector3 place, float range, float heading, float angle, uint color)
    {
        lines.AddArc(place, range, heading, angle, color);
        if (angle >= MathF.Tau)
        {
            return;
        }

        float left = heading - (angle / 2);
        float right = heading + (angle / 2);
        lines.AddLine(place, place + new Vector3(MathF.Sin(left) * range, 0, MathF.Cos(left) * range), color);
        lines.AddLine(place, place + new Vector3(MathF.Sin(right) * range, 0, MathF.Cos(right) * range), color);
    }

    private static uint ColorOf(AwarenessType stage)
    {
        switch (stage)
        {
            case AwarenessType.Curious:
                return Curious;
            case AwarenessType.Suspicious:
                return Suspicious;
            case AwarenessType.Sure:
                return Sure;
            default:
                return Unnoticed;
        }
    }
}
