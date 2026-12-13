using FlickerVoid.EngineLegacy.Attributes.Checks;
using FlickerVoid.EngineLegacy.Attributes.Modifiers;
using FlickerVoid.EngineLegacy.Attributes.Rules;
using FlickerVoid.EngineLegacy.Attributes.Serialization;
using FlickerVoid.EngineLegacy.Attributes.Values;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Attributes;

/// <summary>Adds attributes to a game: the <c>attribute</c>, <c>modifier</c> and <c>check</c> data asset types, the attribute conditions and effects, the <c>attributes</c> component, and the attribute and check services.</summary>
public static class AttributesGameExtensions
{
    /// <summary>Adds attributes; checks roll from <paramref name="random"/>, so tests can seed it, or else from the game's saved random.</summary>
    public static AttributeSystem AddAttributes(this Game game, Random? random = null)
    {
        game.Data.AddResolver(AttributesJsonContext.Default);
        game.Data.Register<AttributeDefinition>("attribute");
        game.Data.Register<ModifierDefinition>("modifier");
        game.Data.Register<CheckDefinition>("check");
        game.Data.RegisterDerived<Condition, AttributeCondition>("attribute");
        game.Data.RegisterDerived<Condition, PassiveCheckCondition>("passiveCheck");
        game.Data.RegisterDerived<Effect, ModifyAttributeEffect>("modifyAttribute");
        game.Data.RegisterDerived<Effect, SetAttributeEffect>("setAttribute");
        game.Data.RegisterDerived<Effect, ApplyModifierEffect>("applyModifier");
        game.Data.RegisterDerived<Effect, RemoveModifierEffect>("removeModifier");
        game.Spawner.Register("attributes", AttributesJsonContext.Default.AttributeSet);

        AttributeSystem attributes = new(game);
        game.Services.AddService(attributes);
        CheckSystem checks = new(attributes, random ?? game.Random);
        game.Services.AddService(checks);
        game.Localization.Declare(CheckSystem.RollLabel);
        return attributes;
    }
}
