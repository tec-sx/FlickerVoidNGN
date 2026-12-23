using System;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>
/// The handling kit, a module a game lists after Props: people pick up, carry, put down, throw and drag them. The game's hand calls
/// <see cref="Hands"/> by a click; rules use the effects <c>pickUpProp</c>, <c>dragProp</c>, <c>putDown</c> and <c>throwAt</c> and the
/// condition <c>holding</c>, so an interactable offers them as it offers anything.
/// </summary>
public sealed class HandlingKit : GameModule
{
    // Before the props' own system, which is at 30, so a held thing goes where its holder is this frame.
    private const int SystemOrder = 25;

    private readonly HandlingSetup _setup;
    private Game? _game;
    private PropTable? _props;
    private Hands? _hands;
    private HandlingSystem? _system;

    public HandlingKit()
        : this(new HandlingSetup())
    {
    }

    public HandlingKit(HandlingSetup setup)
    {
        _setup = setup;
    }

    public override string Name
    {
        get
        {
            return "Handling";
        }
    }

    public Hands Hands
    {
        get
        {
            return _hands!;
        }
    }

    public override void Load(Game game)
    {
        PropsExtension? extension;
        if (!game.Modules.TryGet(out extension))
        {
            throw new InvalidOperationException("The Handling kit needs the Props extension listed before it.");
        }

        _game = game;
        _props = extension!.Props;
        _hands = new Hands(game, _props, _setup);
        _system = new HandlingSystem(_hands);
        game.Rules.RegisterEffect("pickUpProp", ReadPickUp);
        game.Rules.RegisterEffect("dragProp", ReadDrag);
        game.Rules.RegisterEffect("putDown", ReadPutDown);
        game.Rules.RegisterEffect("throwAt", ReadThrow);
        game.Rules.RegisterCondition(HoldingCondition.Name, ReadHolding);
        game.Saves.Register(new HandlingSection(game, _props, _hands));
        game.Frame.Add(FramePhaseType.Logic, _system, SystemOrder);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }

    private Effect ReadPickUp(FieldReader fields)
    {
        HandleEffect effect = Make(HandleEffectType.PickUp);
        effect.Prop = fields.Id("entity"u8);
        return effect;
    }

    private Effect ReadDrag(FieldReader fields)
    {
        HandleEffect effect = Make(HandleEffectType.Drag);
        effect.Prop = fields.Id("entity"u8);
        return effect;
    }

    private Effect ReadPutDown(FieldReader fields)
    {
        HandleEffect effect = Make(HandleEffectType.PutDown);
        effect.At = fields.Id("at"u8);
        return effect;
    }

    private Effect ReadThrow(FieldReader fields)
    {
        HandleEffect effect = Make(HandleEffectType.Throw);
        effect.At = fields.Id("at"u8);
        return effect;
    }

    private Condition ReadHolding(FieldReader fields)
    {
        RuleSubjectType on = fields.Subject(RuleSubjectType.Instigator);
        HoldingCondition condition = new HoldingCondition(_hands!, _game!.Names, on, fields.Id("entity"u8));
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private HandleEffect Make(HandleEffectType type)
    {
        return new HandleEffect(_hands!, _props!, _game!.Names, _game.Transforms, type);
    }
}
