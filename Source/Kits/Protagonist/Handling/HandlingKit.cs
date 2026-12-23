using System;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Handling;

/// <summary>
/// The handling kit, a module a game lists after Props: people pick up, carry, turn, put down, throw and drag them. The game's hand
/// calls <see cref="Hands"/> by a click; rules use the effects <c>pickUpProp</c>, <c>dragProp</c>, <c>putDown</c>, <c>throwAt</c> and
/// <c>turnHeld</c> and the conditions <c>holding</c> and <c>canHandle</c>, so an interactable offers them as it offers anything.
/// </summary>
public sealed class HandlingKit : GameModule
{
    // Before the props' own system, which is at 30, so a held thing goes where its holder is this frame.
    private const int SystemOrder = 25;

    private readonly HandlingSetup _setup;
    private Game? _game;
    private PropTable? _props;
    private Hands? _hands;
    private ThrowArc? _arc;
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
        if (game.Graphics is not null)
        {
            _arc = new ThrowArc(game, _hands);
        }

        _system = new HandlingSystem(game, _hands, _arc);
        game.Rules.RegisterEffect("pickUpProp", ReadPickUp);
        game.Rules.RegisterEffect("dragProp", ReadDrag);
        game.Rules.RegisterEffect("putDown", ReadPutDown);
        game.Rules.RegisterEffect("throwAt", ReadThrow);
        game.Rules.RegisterEffect("turnHeld", ReadTurn);
        game.Rules.RegisterCondition(HoldingCondition.Name, ReadHolding);
        game.Rules.RegisterCondition(CanHandleCondition.Name, ReadCanHandle);
        game.Saves.Register(new HandlingSection(game, _props, _hands));
        game.Frame.Add(FramePhaseType.Logic, _system, SystemOrder);
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }

        _arc?.Clear();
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

    private Effect ReadTurn(FieldReader fields)
    {
        HandleEffect effect = Make(HandleEffectType.Turn);
        effect.Degrees = fields.Number("degrees"u8, 45, -360, 360);
        return effect;
    }

    private Condition ReadCanHandle(FieldReader fields)
    {
        int by = fields.Word("by"u8, CanHandleCondition.Ways, 0);
        CanHandleCondition condition = new CanHandleCondition(_hands!, _props!, _game!.Names, fields.Id("entity"u8), by);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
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
