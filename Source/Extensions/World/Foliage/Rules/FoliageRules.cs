using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Rules;

/// <summary>Reads the condition <c>plantNear</c> and the effects <c>fellPlant</c>, <c>clearPlants</c> and <c>regrowPlants</c>.</summary>
internal sealed class FoliageRules
{
    private readonly Game _game;
    private readonly FoliageTable _plants;

    public FoliageRules(Game game, FoliageTable plants)
    {
        _game = game;
        _plants = plants;
    }

    public void Register(RuleTypes rules)
    {
        rules.RegisterCondition(PlantNearCondition.Name, ReadNear);
        rules.RegisterEffect("fellPlant", ReadFell);
        rules.RegisterEffect("clearPlants", ReadClear);
        rules.RegisterEffect("regrowPlants", ReadRegrow);
    }

    private Condition ReadNear(FieldReader fields)
    {
        FoliageSubject subject = new FoliageSubject(_game, fields);
        bool felled = fields.Switch("felled"u8, false);
        PlantNearCondition condition = new PlantNearCondition(_plants, subject, felled);
        condition.FailureText = fields.Localized("failureText"u8);
        return condition;
    }

    private Effect ReadFell(FieldReader fields)
    {
        return Make(fields, FoliageEffectType.Fell);
    }

    private Effect ReadClear(FieldReader fields)
    {
        return Make(fields, FoliageEffectType.Clear);
    }

    private Effect ReadRegrow(FieldReader fields)
    {
        return Make(fields, FoliageEffectType.Regrow);
    }

    private FoliageEffect Make(FieldReader fields, FoliageEffectType type)
    {
        FoliageSubject subject = new FoliageSubject(_game, fields);
        return new FoliageEffect(_plants, subject, type);
    }
}
