using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Foliage.Rules;

/// <summary>The plants a rule is about: those of a <c>species</c>, or of any, within a <c>radius</c> of the <c>entity</c> it names, else of the rule's target.</summary>
internal readonly struct FoliageSubject
{
    private readonly Game _game;
    private readonly EntityId _id;

    public readonly Tag Species;
    public readonly float Radius;

    public FoliageSubject(Game game, FieldReader fields)
    {
        _game = game;
        _id = fields.Id("entity"u8);
        Species = fields.Tag("species"u8, game.Tags);
        Radius = fields.Number("radius"u8, 3, 0.1f, 50);
    }

    /// <summary>False when nobody stands there.</summary>
    public bool TryFind(in RuleContext context, out Vector3 place)
    {
        Entity entity = context.Target;
        if (!_id.IsNone)
        {
            entity = _game.Names.Find(_id);
        }

        if (!_game.Transforms.Has(entity))
        {
            place = default;
            return false;
        }

        place = _game.Transforms.GetWorldPosition(entity);
        return true;
    }
}
