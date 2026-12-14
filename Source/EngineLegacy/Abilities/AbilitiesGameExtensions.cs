using FlickerVoid.EngineLegacy.Abilities.Activation;
using FlickerVoid.EngineLegacy.Abilities.Costs;
using FlickerVoid.EngineLegacy.Abilities.Definitions;
using FlickerVoid.EngineLegacy.Abilities.Rules;
using FlickerVoid.EngineLegacy.Abilities.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Abilities;

/// <summary>Adds abilities to a game, after attributes: the <c>ability</c>, <c>abilitySet</c> and <c>abilityTagRelationships</c> data asset types, the costs, the ability rules (the <c>activateAbility</c> and <c>gameplayEvent</c> effects, the <c>canActivateAbility</c> condition), the <c>abilities</c> component and the ability service.</summary>
public static class AbilitiesGameExtensions
{
    public static AbilitySystem AddAbilities(this Game game)
    {
        game.Data.AddResolver(AbilitiesJsonContext.Default);
        game.Data.Register<AbilityDefinition>("ability");
        game.Data.Register<AbilitySetDefinition>("abilitySet");
        game.Data.Register<AbilityTagRelationshipsDefinition>("abilityTagRelationships");
        game.Data.RegisterDerived<AbilityCost, AttributeCost>("attributeCost");
        game.Data.RegisterDerived<Effect, ActivateAbilityEffect>("activateAbility");
        game.Data.RegisterDerived<Effect, SendGameplayEventEffect>("gameplayEvent");
        game.Data.RegisterDerived<Condition, CanActivateAbilityCondition>("canActivateAbility");
        game.Spawner.Register("abilities", AbilitiesJsonContext.Default.GrantedAbilities);

        AbilitySystem abilities = new(game);
        game.Services.AddService(abilities);
        return abilities;
    }
}
