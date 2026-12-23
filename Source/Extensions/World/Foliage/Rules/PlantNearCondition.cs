using System.Numerics;
using Straylight.Extensions.Foliage.Placing;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Rules;

/// <summary>
/// The condition "plantNear": <c>{ "type": "plantNear", "species": "Plant.Tree.Oak", "radius": 3, "felled": false }</c>, whether such a
/// plant stands near the target or the entity named, or lies felled there.
/// </summary>
public sealed class PlantNearCondition : Condition
{
    public const string Name = "plantNear";

    private readonly FoliageTable _plants;
    private readonly FoliageSubject _subject;
    private readonly bool _felled;

    internal PlantNearCondition(FoliageTable plants, FoliageSubject subject, bool felled)
    {
        _plants = plants;
        _subject = subject;
        _felled = felled;
    }

    public override bool Evaluate(in RuleContext context)
    {
        Vector3 place;
        PlantHit hit;
        return _subject.TryFind(in context, out place) && _plants.TryGetNearest(place, _subject.Radius, _subject.Species, _felled, out hit);
    }
}
