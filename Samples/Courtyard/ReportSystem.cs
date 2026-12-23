using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// Prints what happened this frame, with the game's time: each walker entering a state, starting to walk or standing still, bowing,
/// coming into or leaving an area, and bodies meeting faster than a metre a second; it counts each walker's steps, by the walker's
/// id, which a loaded save keeps. Who left an area by going with a loaded save is not told.
/// </summary>
public sealed class ReportSystem : GameSystem
{
    public const string BodyMachine = "Body";

    private const float HardSpeed = 1;

    private readonly Game _game;
    private readonly CourtyardKit _kit;
    private readonly Dictionary<EntityId, string> _bodies = new Dictionary<EntityId, string>();
    private readonly Dictionary<EntityId, int> _steps = new Dictionary<EntityId, int>();

    public ReportSystem(CourtyardKit kit)
        : base("report")
    {
        _kit = kit;
        _game = kit.Game;
    }

    public int GetSteps(Entity walker)
    {
        EntityId id = _game.Names.GetId(walker);
        int steps;
        _steps.TryGetValue(id, out steps);
        return steps;
    }

    public override void Update(in FrameTime time)
    {
        ReportCameraEvents(time);
        ReadOnlySpan<BehaviourEvent> events = _game.Behaviour.Events;
        for (int i = 0; i < events.Length; i++)
        {
            BehaviourEvent change = events[i];
            if (change.Type != BehaviourEventType.Entered)
            {
                continue;
            }

            string name = _game.Names.GetName(change.Agent);
            string state = _game.Tags.GetName(change.State);
            Print(time, name.PadRight(5) + " " + state);
        }

        ReportBodies(time);
        ReportAnimationEvents(time);
        ReportSenses(time);
        TriggerTable triggers = _game.Physics.Triggers;
        ReadOnlySpan<TriggerEvent> entered = triggers.Entered;
        for (int i = 0; i < entered.Length; i++)
        {
            Print(time, _game.Names.GetName(entered[i].Other).PadRight(5) + " comes into " + _game.Tags.GetName(entered[i].Kind));
        }

        ReadOnlySpan<TriggerEvent> left = triggers.Left;
        for (int i = 0; i < left.Length; i++)
        {
            if (!_game.Entities.IsAlive(left[i].Other))
            {
                continue;
            }

            Print(time, _game.Names.GetName(left[i].Other).PadRight(5) + " leaves " + _game.Tags.GetName(left[i].Kind));
        }

        ReadOnlySpan<ContactEvent> contacts = _game.Physics.Contacts;
        for (int i = 0; i < contacts.Length; i++)
        {
            ContactEvent contact = contacts[i];
            if (!contact.Began || contact.Speed < HardSpeed)
            {
                continue;
            }

            string speed = contact.Speed.ToString("0.0", CultureInfo.InvariantCulture);
            Print(time, _game.Names.GetName(contact.B).PadRight(5) + " meets " + _game.Names.GetName(contact.A) + " at " + speed + " m/s");
        }
    }

    private void ReportSenses(in FrameTime time)
    {
        ReadOnlySpan<AwarenessEvent> events = _game.Events.Get<AwarenessEvent>().AsSpan();
        for (int i = 0; i < events.Length; i++)
        {
            AwarenessEvent passed = events[i];
            if (passed.Type == AwarenessEventType.Rose)
            {
                string at = passed.Point.X.ToString("0.00", CultureInfo.InvariantCulture) + ", " + passed.Point.Z.ToString("0.00", CultureInfo.InvariantCulture);
                Print(time, _game.Names.GetName(passed.Perceiver).PadRight(5) + " is " + passed.Stage + " of " + _game.Names.GetName(passed.Subject) + " by " + passed.Sense + " at " + at);
            }
        }
    }

    private void ReportBodies(in FrameTime time)
    {
        AnimatorTable animators = _game.Animation.Animators;
        ReadOnlySpan<Entity> walkers = _kit.Walkers.Entities;
        for (int i = 0; i < walkers.Length; i++)
        {
            Entity walker = walkers[i];
            if (!animators.Has(walker))
            {
                continue;
            }

            EntityId id = _game.Names.GetId(walker);
            string state = animators.GetState(walker, BodyMachine);
            string? before;
            if (_bodies.TryGetValue(id, out before) && before == state)
            {
                continue;
            }

            _bodies[id] = state;
            if (before is null && state == "Idle")
            {
                continue;
            }

            string doing;
            switch (state)
            {
                case "Walk":
                    doing = "walks";
                    break;
                case "Idle":
                    doing = "stands";
                    break;
                default:
                    doing = "is in " + state;
                    break;
            }

            Print(time, _game.Names.GetName(walker).PadRight(5) + " " + doing);
        }
    }

    private void ReportCameraEvents(in FrameTime time)
    {
        CameraExtension? camera;
        if (!_game.Modules.TryGet(out camera) || camera!.Director is null)
        {
            return;
        }

        ReadOnlySpan<CameraEvent> events = camera.Director.Events;
        for (int i = 0; i < events.Length; i++)
        {
            CameraEvent passed = events[i];
            if (passed.Type == CameraEventType.Live)
            {
                string name = _game.Names.GetName(passed.Camera);
                if (name.Length == 0)
                {
                    name = "driving kit's camera";
                }

                Print(time, "the " + name + " is live");
            }
        }
    }

    private void ReportAnimationEvents(in FrameTime time)
    {
        ReadOnlySpan<AnimationEvent> events = _game.Animation.Events;
        for (int i = 0; i < events.Length; i++)
        {
            AnimationEvent passed = events[i];
            if (passed.Name == KeeperBody.StepEvent)
            {
                EntityId id = _game.Names.GetId(passed.Actor);
                _steps[id] = GetSteps(passed.Actor) + 1;
            }
            else if (passed.Name == "Bow")
            {
                Print(time, _game.Names.GetName(passed.Actor).PadRight(5) + " bows");
            }
        }
    }

    /// <summary>Whether lines are left unprinted, as the stress yard's hundred walkers would flood the console and its cost.</summary>
    public static bool Quiet;

    /// <summary>A line with the game's time in front.</summary>
    public static void Print(in FrameTime time, string text)
    {
        if (Quiet)
        {
            return;
        }

        string seconds = time.Total.ToString("0.00", CultureInfo.InvariantCulture);
        Console.WriteLine(seconds.PadLeft(6) + " s  " + text);
    }
}
