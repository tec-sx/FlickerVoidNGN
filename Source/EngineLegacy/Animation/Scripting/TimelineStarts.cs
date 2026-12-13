using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Gameplay.Entities;
using FlickerVoid.EngineLegacy.Runtime.Entities;

namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>Finds who a starter plays a timeline on and toward: the entity of the name it gives, else the one the rules give.</summary>
internal static class TimelineStarts
{
    public static Entity Find(AnimationSystem animation, string name, IEntityView? view)
    {
        if (name.Length > 0)
        {
            return animation.FindNamed(name);
        }

        if (view is WorldEntityView entity)
        {
            return entity.Entity;
        }

        return Entity.Null;
    }
}
