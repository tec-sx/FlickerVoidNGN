using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Framework.Entities;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Presentation.Graphics.Looks;

/// <summary>
/// Who wants which entity outlined, by reason: the pointer over it, the focus on it, a quest pointing at it. The newest request
/// shows; withdrawing it brings back the one before, so a reason never has to know what others asked for. Asking again for a reason
/// already asked moves it to the top with its new colour. Requests are kept whether or not the entity has a look yet; its look takes
/// the outline when it comes. Pattern: data-oriented table.
/// </summary>
public sealed class OutlineRequests
{
    private readonly EntityMap _map = new EntityMap(64);
    private readonly List<Entity> _changed = new List<Entity>();
    private List<Asked>[] _requests;

    public OutlineRequests()
    {
        _requests = new List<Asked>[_map.Capacity];
    }

    /// <summary>Entities with at least one request.</summary>
    public int Count
    {
        get
        {
            return _map.Count;
        }
    }

    public void Request(Entity entity, Tag reason, Vector3 color)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            row = _map.Add(entity);
            if (row == _requests.Length)
            {
                Array.Resize(ref _requests, _map.Capacity);
            }

            if (_requests[row] is null)
            {
                _requests[row] = new List<Asked>(2);
            }
        }

        List<Asked> requests = _requests[row];
        RemoveReason(requests, reason);
        requests.Add(new Asked(reason, color));
        _changed.Add(entity);
    }

    /// <summary>Takes the reason's request back; false when the entity had none for it.</summary>
    public bool Withdraw(Entity entity, Tag reason)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            return false;
        }

        List<Asked> requests = _requests[row];
        if (!RemoveReason(requests, reason))
        {
            return false;
        }

        if (requests.Count == 0)
        {
            RemoveRow(entity);
        }

        _changed.Add(entity);
        return true;
    }

    /// <summary>The colour of the request that shows; false while nobody asks for the entity's outline.</summary>
    public bool TryGetColor(Entity entity, out Vector3 color)
    {
        int row = _map.GetRow(entity);
        if (row < 0)
        {
            color = Vector3.Zero;
            return false;
        }

        List<Asked> requests = _requests[row];
        color = requests[requests.Count - 1].Color;
        return true;
    }

    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        for (int i = 0; i < destroyed.Length; i++)
        {
            if (_map.Has(destroyed[i]))
            {
                RemoveRow(destroyed[i]);
            }
        }
    }

    /// <summary>The entities whose outline changed since the last call, each perhaps more than once; the caller clears it.</summary>
    internal List<Entity> TakeChanged()
    {
        return _changed;
    }

    private void RemoveRow(Entity entity)
    {
        int row;
        int moved;
        _map.Remove(entity, out row, out moved);
        List<Asked> emptied = _requests[row];
        emptied.Clear();
        if (row != moved)
        {
            // The emptied list goes to the freed row, so lists are reused as entities come and go.
            _requests[row] = _requests[moved];
            _requests[moved] = emptied;
        }
    }

    private static bool RemoveReason(List<Asked> requests, Tag reason)
    {
        for (int i = 0; i < requests.Count; i++)
        {
            if (requests[i].Reason == reason)
            {
                requests.RemoveAt(i);
                return true;
            }
        }

        return false;
    }

    private readonly struct Asked
    {
        public readonly Tag Reason;
        public readonly Vector3 Color;

        public Asked(Tag reason, Vector3 color)
        {
            Reason = reason;
            Color = color;
        }
    }
}
