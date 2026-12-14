using Arch.Core;

using FlickerVoid.EngineLegacy.Animation.Frames;
using FlickerVoid.EngineLegacy.Cameras.Directing;
using FlickerVoid.EngineLegacy.Gameplay.Tags;

namespace FlickerVoid.EngineLegacy.Animation.Scripting;

/// <summary>Plays a shot's <see cref="ShotTimelines"/> as the director makes it live and as it reaches their markers.</summary>
internal sealed class ShotTimelineStarter(World world, AnimationSystem animation)
{
    public void HandleChanged(in ShotChangedEvent changed) => Start(changed.Current, Tag.None);

    public void HandleMarker(in ShotMarkerEvent marker) => Start(marker.Shot, marker.Marker);

    private void Start(Entity shot, Tag marker)
    {
        if (!world.IsAlive(shot) || !world.TryGet(shot, out ShotTimelines timelines))
        {
            return;
        }

        foreach (ShotTimelinePlay play in timelines.Plays)
        {
            if (!play.Marker.Equals(marker))
            {
                continue;
            }

            Entity player = animation.FindNamed(play.Player);
            Entity target = Entity.Null;
            if (play.Target.Length > 0)
            {
                target = animation.FindNamed(play.Target);
            }

            animation.PlayTimeline(player, play.Timeline, target);
        }
    }
}
