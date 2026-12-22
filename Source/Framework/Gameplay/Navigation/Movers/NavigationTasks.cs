using System.Numerics;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Gameplay.Navigation.Movers;

/// <summary>What the navigation tasks share: the value key they read, and the point a value names.</summary>
internal static class NavigationTasks
{
    public static Tag ReadKey(TagRegistry tags, FieldReader fields)
    {
        Tag key = fields.Tag("to"u8, tags);
        if (key.IsNone)
        {
            fields.Tell("to"u8, "is left out.");
        }

        return key;
    }

    /// <summary>A point value's point, or where an entity value's entity is; false for any other value.</summary>
    public static bool TryGetPoint(TransformManager transforms, BehaviourValue value, out Vector3 point)
    {
        point = Vector3.Zero;
        if (value.Kind == BehaviourValueKindType.Point)
        {
            point = value.AsPoint;
            return true;
        }

        if (value.Kind != BehaviourValueKindType.Entity)
        {
            return false;
        }

        Entity entity = value.AsEntity;
        if (entity.IsNone || !transforms.Has(entity))
        {
            return false;
        }

        point = transforms.GetWorldPosition(entity);
        return true;
    }
}
