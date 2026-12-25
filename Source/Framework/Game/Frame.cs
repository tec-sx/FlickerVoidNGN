using System;

namespace Straylight.Framework;

/// <summary>
/// The modules' systems in the six places of the frame, each place in order. The managers are called by the game by name; only the
/// systems are listed here. A system added or removed while a place runs takes effect from the next time that place runs.
/// </summary>
public sealed class Frame
{
    private const int PhaseCount = 6;

    /// <summary>Where the last frame's time went, part by part and system by system.</summary>
    public readonly FrameProfile Profile = new FrameProfile();

    // Each place's lists are made anew when they change, so a place that is running keeps the lists it started with.
    private readonly GameSystem[][] _systems = new GameSystem[PhaseCount][];
    private readonly int[][] _orders = new int[PhaseCount][];

    public Frame()
    {
        for (int phase = 0; phase < PhaseCount; phase++)
        {
            _systems[phase] = Array.Empty<GameSystem>();
            _orders[phase] = Array.Empty<int>();
        }
    }

    /// <summary>Systems of a lower order run first; of the same order, in the order they were added.</summary>
    public void Add(FramePhaseType phase, GameSystem system, int order = 0)
    {
        int index = (int)phase;
        GameSystem[] oldSystems = _systems[index];
        int[] oldOrders = _orders[index];
        int count = oldSystems.Length;
        int place = count;
        while (place > 0 && oldOrders[place - 1] > order)
        {
            place--;
        }

        GameSystem[] systems = new GameSystem[count + 1];
        int[] orders = new int[count + 1];
        Array.Copy(oldSystems, 0, systems, 0, place);
        Array.Copy(oldOrders, 0, orders, 0, place);
        systems[place] = system;
        orders[place] = order;
        Array.Copy(oldSystems, place, systems, place + 1, count - place);
        Array.Copy(oldOrders, place, orders, place + 1, count - place);
        _systems[index] = systems;
        _orders[index] = orders;
    }

    public bool Remove(GameSystem system)
    {
        for (int phase = 0; phase < PhaseCount; phase++)
        {
            int place = Array.IndexOf(_systems[phase], system);
            if (place < 0)
            {
                continue;
            }

            GameSystem[] oldSystems = _systems[phase];
            int[] oldOrders = _orders[phase];
            int count = oldSystems.Length - 1;
            GameSystem[] systems = new GameSystem[count];
            int[] orders = new int[count];
            Array.Copy(oldSystems, 0, systems, 0, place);
            Array.Copy(oldOrders, 0, orders, 0, place);
            Array.Copy(oldSystems, place + 1, systems, place, count - place);
            Array.Copy(oldOrders, place + 1, orders, place, count - place);
            _systems[phase] = systems;
            _orders[phase] = orders;
            return true;
        }

        return false;
    }

    public ReadOnlySpan<GameSystem> GetSystems(FramePhaseType phase)
    {
        return _systems[(int)phase];
    }
}
