using System.Numerics;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Rules;

/// <summary>An effect on the plants near the target or the entity named: the nearest is felled, away from it, or all are cleared or regrown.</summary>
public sealed class FoliageEffect : Effect
{
    private readonly FoliageTable _plants;
    private readonly FoliageSubject _subject;

    public readonly FoliageEffectType Type;

    internal FoliageEffect(FoliageTable plants, FoliageSubject subject, FoliageEffectType type)
    {
        _plants = plants;
        _subject = subject;
        Type = type;
    }

    public override void Apply(in RuleContext context)
    {
        Vector3 place;
        if (!_subject.TryFind(in context, out place))
        {
            return;
        }

        switch (Type)
        {
            case FoliageEffectType.Fell:
                PlantHit hit;
                if (_plants.TryGetNearest(place, _subject.Radius, _subject.Species, false, out hit))
                {
                    _plants.Fell(hit.Plant, hit.Position - place);
                }

                break;
            case FoliageEffectType.Clear:
                _plants.Clear(place, _subject.Radius, _subject.Species);
                break;
            default:
                _plants.Regrow(place, _subject.Radius);
                break;
        }
    }
}
