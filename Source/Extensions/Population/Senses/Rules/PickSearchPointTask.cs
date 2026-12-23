using System;
using System.Numerics;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses.Rules;

/// <summary>
/// Gives an agent the next place to look at round where it last knew somebody: <c>{ "type": "pickSearchPoint", "around":
/// "Senses.Point", "radius": 4, "most": 3, "into": "Guard.Goal" }</c>, before a <c>moveTo</c> in the same state. The places turn about
/// the middle, the same each time; it fails once it gave them all, and starts again round another middle.
/// </summary>
public sealed class PickSearchPointTask : BehaviourTask
{
    // The angle that never falls on the last places' own.
    private const float Turn = 2.39996f;
    private const float NearestGround = 2;
    private const float SameCentre = 0.5f;

    private readonly AwarenessTable _awareness;
    private readonly Game _game;

    public Tag Around;
    public Tag Into;
    public float Radius;
    public int Most;

    internal PickSearchPointTask(AwarenessTable awareness, Game game)
    {
        _awareness = awareness;
        _game = game;
    }

    public override void Enter(ReadOnlySpan<Entity> agents, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            int row = _awareness.FindRow(agents[i]);
            if (row < 0)
            {
                continue;
            }

            ref PerceiverRow searcher = ref _awareness.GetRow(row);
            BehaviourValue around = context.Behaviour.GetValue(agents[i], Around);
            Vector3 point = Vector3.Zero;
            searcher.SearchEnded = around.Kind != BehaviourValueKindType.Point || !TryPick(ref searcher, around.AsPoint, out point);
            if (!searcher.SearchEnded)
            {
                context.Behaviour.SetValue(agents[i], Into, BehaviourValue.From(point));
            }
        }
    }

    public override void Update(ReadOnlySpan<Entity> agents, Span<TaskStatusType> status, in BehaviourContext context)
    {
        for (int i = 0; i < agents.Length; i++)
        {
            int row = _awareness.FindRow(agents[i]);
            status[i] = TaskStatusType.Succeeded;
            if (row < 0 || _awareness.GetRow(row).SearchEnded)
            {
                status[i] = TaskStatusType.Failed;
            }
        }
    }

    internal static PickSearchPointTask Read(AwarenessTable awareness, Game game, FieldReader fields)
    {
        PickSearchPointTask task = new PickSearchPointTask(awareness, game);
        task.Around = fields.Tag("around"u8, game.Tags);
        task.Into = fields.Tag("into"u8, game.Tags);
        if (task.Around.IsNone || task.Into.IsNone)
        {
            fields.TellWhole("names the key it searches around and the one it writes into.");
        }

        task.Radius = fields.Number("radius"u8, 4, 0.5f, 100);
        task.Most = fields.Int("most"u8, 3, 1, 100);
        return task;
    }

    // A place with no ground near is passed over.
    private bool TryPick(ref PerceiverRow searcher, Vector3 centre, out Vector3 point)
    {
        if (Vector3.Distance(searcher.SearchCentre, centre) > SameCentre)
        {
            searcher.SearchCentre = centre;
            searcher.Searched = 0;
        }

        while (searcher.Searched < Most)
        {
            int index = searcher.Searched;
            searcher.Searched++;
            float away = Radius * (0.5f + (0.5f * index / Most));
            Vector3 wanted = centre + new Vector3(MathF.Sin(index * Turn) * away, 0, MathF.Cos(index * Turn) * away);
            if (_game.Navigation.Paths.FindNearest(wanted, NearestGround, out point))
            {
                return true;
            }
        }

        searcher.Searched = 0;
        point = centre;
        return false;
    }
}
