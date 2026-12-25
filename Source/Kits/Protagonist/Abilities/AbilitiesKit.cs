using System;
using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes;

namespace Straylight.Kits.Abilities;

/// <summary>What people can do beyond walking and using things, granted by the modifiers of the Attributes kit, which a game lists before it.</summary>
public sealed class AbilitiesKit : GameModule
{
    private AbilityManager? _abilities;
    private AbilitiesSystem? _system;

    public override string Name
    {
        get
        {
            return "Abilities";
        }
    }

    public AbilityManager Abilities
    {
        get
        {
            return _abilities!;
        }
    }

    public override void Load(Game game)
    {
        AttributesKit? attributes;
        if (!game.Modules.TryGet<AttributesKit>(out attributes))
        {
            throw new InvalidOperationException("The Abilities kit needs the Attributes kit listed before it.");
        }

        AbilitiesJson json = new AbilitiesJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("ability", json.AbilityDefinition);
        Tag running = game.Tags.Declare("Ability.Running");
        EventList<AbilityEvent> events = game.Events.Declare<AbilityEvent>(this);
        _abilities = new AbilityManager(game, attributes!.Sheets, running, events);
        AbilityRuleReader reader = new AbilityRuleReader(_abilities, game.Definitions, game.Tags);
        reader.Register(game.Rules, game.Behaviour.Tasks);
        game.Saves.Register(new AbilitiesSection(_abilities));
        _system = new AbilitiesSystem(game, _abilities, attributes.Sheets);
        game.Frame.Add(FramePhaseType.Logic, _system, AbilitiesSystem.Order);
    }

    public override void Tell(Game game, DebugText line)
    {
        line.Add("abilities running ").Add(_abilities!.RunCount).End();
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }
}
