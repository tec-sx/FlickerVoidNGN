using Straylight.Engine.Services.Logging;
using Straylight.Framework;
using Straylight.Framework.Events;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Kits.Attributes.Modifiers;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>
/// The attributes kit, a module a game lists: the data <c>attribute</c>, <c>modifier</c>, <c>check</c> and <c>sheet</c>; the scene kind
/// <c>attributes</c>; the conditions <c>attribute</c>, <c>hasModifier</c>, <c>canTake</c>, <c>check</c> and <c>checkIs</c>; the effects
/// <c>changeAttribute</c>, <c>setAttribute</c>, <c>applyModifier</c>, <c>removeModifier</c>, <c>tellPerson</c>, <c>rollCheck</c> and
/// <c>forgetCheck</c>; what rolls the checks requirements name; and the event lists of <see cref="SheetEvent"/> and
/// <see cref="CheckEvent"/>.
/// </summary>
public sealed class AttributesKit : GameModule
{
    /// <summary>The branch of what a person does or goes through that may end modifiers.</summary>
    public const string PersonEvents = "Person";
    public const string Rested = "Person.Rested";

    /// <summary>Told by the kit to every kept person as the game travels to another scene.</summary>
    public const string LeftScene = "Person.LeftScene";

    private Sheets? _sheets;
    private Checks? _checks;
    private AttributesSystem? _system;
    private long _workedOut;

    public override string Name
    {
        get
        {
            return "Attributes";
        }
    }

    public Sheets Sheets
    {
        get
        {
            return _sheets!;
        }
    }

    public Checks Checks
    {
        get
        {
            return _checks!;
        }
    }

    public override void Load(Game game)
    {
        game.Definitions.Declare<AttributeDefinition>();
        game.Definitions.Declare<ModifierDefinition>();
        AttributesJson json = new AttributesJson(game.Rules.CreateJsonOptions());
        game.Definitions.RegisterKind("attribute", json.AttributeDefinition);
        game.Definitions.RegisterKind("modifier", json.ModifierDefinition);
        game.Definitions.RegisterKind("check", json.CheckDefinition);
        game.Definitions.RegisterKind("sheet", json.SheetDefinition);
        game.Tags.Declare(Rested);
        Tag leftScene = game.Tags.Declare(LeftScene);
        LogCategory log = game.Engine.Log.Category("Attributes");
        AttributesKind kind = new AttributesKind(game.Definitions, game.Tags, game.Names, log);
        EventList<SheetEvent> events = game.Events.Declare<SheetEvent>(this);
        EventList<CheckEvent> rolls = game.Events.Declare<CheckEvent>(this);
        _sheets = new Sheets(game, kind, events);
        kind.Sheets = _sheets;
        game.Components.Register(kind);
        _checks = new Checks(game, _sheets, rolls);
        game.Rules.Checks = _checks;
        AttributeRuleReader reader = new AttributeRuleReader(_sheets, _checks, game.Rules, game.Definitions, game.Tags);
        reader.Register();
        game.Saves.Register(new AttributesSection(_sheets, _checks));
        _system = new AttributesSystem(game, _sheets, _checks, leftScene);
        game.Frame.Add(FramePhaseType.Logic, _system, AttributesSystem.Order);
    }

    public override void Start(Game game)
    {
        _sheets!.Start();
    }

    public override void Tell(Game game, DebugText line)
    {
        int modifiers = 0;
        for (int i = 0; i < _sheets!.All.Count; i++)
        {
            modifiers += _sheets.All[i].Modifiers.Length;
        }

        line.Add("sheets ").Add(_sheets.All.Count).Add(", modifiers ").Add(modifiers).Add(", worked out ").Add(_sheets.WorkedOut - _workedOut)
            .Add(", checks kept ").Add(_checks!.Count).End();
        _workedOut = _sheets.WorkedOut;
    }

    public override void Unload(Game game)
    {
        if (_system is not null)
        {
            game.Frame.Remove(_system);
        }
    }
}
