using System;
using Straylight.Engine.Input;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Saves;

namespace Straylight.Samples.Courtyard;

/// <summary>The run of the gate, played with no window and no hand named: it clicks on a keeper, saves the game and two seconds later loads it back.</summary>
public sealed class GateHand : Hand
{
    private const int ClickFrame = 270;
    private const int SaveFrame = 300;
    private const int LoadFrame = 420;
    private const string Slot = "Courtyard";

    private static readonly EntityId Keeper = new EntityId(4);

    private int _frame;

    public GateHand(Game game)
        : base(game)
    {
    }

    /// <summary>Whether the save it wrote could not be read.</summary>
    public bool Failed { get; private set; }

    public override void Update(in FrameTime time)
    {
        _frame++;
        if (_frame == ClickFrame)
        {
            Entity keeper = Game.Names.Find(Keeper);
            ClickOn(keeper);
        }
        else if (_frame == ClickFrame + 1)
        {
            Add(InputEvent.ButtonUp(MouseButton.Left));
        }
        else if (_frame == SaveFrame)
        {
            Game.Saves.Write(Slot, SaveKindType.Manual);
            Console.WriteLine("  saving");
        }
        else if (_frame == LoadFrame)
        {
            string problem;
            Failed = !Game.Saves.Load(Slot, out problem);
            Console.WriteLine(Failed ? problem : "  loading the save");
        }
    }
}
