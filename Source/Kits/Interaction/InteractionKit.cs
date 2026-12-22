using System.Text.Json;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Gameplay.Physics.Layers;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Kits.Interaction.Interactables;
using Straylight.Kits.Interaction.Interactors;
using Straylight.Kits.Interaction.Locks;
using Straylight.Kits.Interaction.Toggles;

namespace Straylight.Kits.Interaction;

/// <summary>
/// The interaction kit, a module a game lists: the definitions <c>interactable</c> and <c>interactor</c>; the scene kinds
/// <c>interactable</c>, <c>interactor</c>, <c>lock</c> and <c>toggle</c>; the conditions <c>locked</c> and <c>toggledOn</c>; the effects
/// <c>lock</c>, <c>unlock</c> and <c>toggle</c>; the event list of <see cref="InteractionEvent"/>; and the system that runs them. The
/// player's interactors read the game's actions; the hovered layers are all of them unless the game chose some.
/// </summary>
public sealed class InteractionKit : GameModule
{
    private readonly string _defaultInput;
    private Interactions? _interactions;
    private InteractionSystem? _system;

    /// <summary>A kit whose offers that name no input are done by <c>Input.Use</c>.</summary>
    public InteractionKit()
        : this("Input.Use")
    {
    }

    public InteractionKit(string defaultInput)
    {
        _defaultInput = defaultInput;
    }

    public override string Name
    {
        get
        {
            return "Interaction";
        }
    }

    public Interactions Interactions
    {
        get
        {
            return _interactions!;
        }
    }

    public override void Load(Game game)
    {
        InteractionJson json = new InteractionJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("interactable", json.InteractableDefinition);
        game.Definitions.RegisterKind("interactor", json.InteractorDefinition);
        InteractableKind interactables = new InteractableKind(game.Definitions, game.Tags);
        InteractorKind interactors = new InteractorKind(game.Definitions, game.Tags, game.EntityTags);
        LockKind locks = new LockKind(game.RuleChanges);
        ToggleKind toggles = new ToggleKind(game.Rules, game.RuleChanges);
        game.Components.Register(interactables);
        game.Components.Register(interactors);
        game.Components.Register(locks);
        game.Components.Register(toggles);
        EventList<InteractionEvent> events = game.Events.Declare<InteractionEvent>(this);
        Tag input = game.Tags.Declare(_defaultInput);
        game.Tags.Declare("Interactable");
        game.Tags.Declare("Interactor");
        game.Tags.Declare("Interaction.Action");
        _interactions = new Interactions(game, input, interactables, interactors, locks, toggles, events);
        Reader reader = new Reader(locks, toggles, game.Names);
        game.Rules.RegisterCondition(LockedCondition.Name, reader.ReadLocked);
        game.Rules.RegisterCondition(ToggledCondition.Name, reader.ReadToggled);
        game.Rules.RegisterEffect(SetLockedEffect.LockName, reader.ReadLock);
        game.Rules.RegisterEffect(SetLockedEffect.UnlockName, reader.ReadUnlock);
        game.Rules.RegisterEffect(ToggleEffect.Name, reader.ReadToggle);
        game.Rules.SetEntity(LockedCondition.Name, RuleThing.EntityKey);
        game.Rules.SetEntity(ToggledCondition.Name, RuleThing.EntityKey);
        game.Rules.SetEntity(SetLockedEffect.LockName, RuleThing.EntityKey);
        game.Rules.SetEntity(SetLockedEffect.UnlockName, RuleThing.EntityKey);
        game.Rules.SetEntity(ToggleEffect.Name, RuleThing.EntityKey);
        _system = new InteractionSystem(game, _interactions);
        game.Frame.Add(FramePhaseType.Logic, _system);
    }

    public override void Start(Game game)
    {
        if (game.Input is null)
        {
            return;
        }

        _interactions!.Input = game.Input;
        if (game.Input.Pointer.HoverLayers.Bits == 0)
        {
            game.Input.Pointer.HoverLayers = LayerMask.All;
        }
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    /// <summary>Reads the kit's conditions and effects with the tables they ask.</summary>
    private sealed class Reader
    {
        private readonly LockKind _locks;
        private readonly ToggleKind _toggles;
        private readonly EntityNames _names;

        public Reader(LockKind locks, ToggleKind toggles, EntityNames names)
        {
            _locks = locks;
            _toggles = toggles;
            _names = names;
        }

        public LockedCondition ReadLocked(JsonElement data)
        {
            return LockedCondition.Read(_locks, _names, data);
        }

        public ToggledCondition ReadToggled(JsonElement data)
        {
            return ToggledCondition.Read(_toggles, _names, data);
        }

        public SetLockedEffect ReadLock(JsonElement data)
        {
            RuleThing thing = RuleThing.Read(data);
            return new SetLockedEffect(_locks, _names, thing, true);
        }

        public SetLockedEffect ReadUnlock(JsonElement data)
        {
            RuleThing thing = RuleThing.Read(data);
            return new SetLockedEffect(_locks, _names, thing, false);
        }

        public ToggleEffect ReadToggle(JsonElement data)
        {
            RuleThing thing = RuleThing.Read(data);
            FieldReader fields = FieldReader.ForRule(data);
            JsonElement value;
            bool flips = !fields.TryGet("to"u8, out value);
            bool to = fields.Switch("to"u8, false);
            return new ToggleEffect(_toggles, _names, thing, flips, to);
        }
    }
}
