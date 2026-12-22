using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Extensions.Gameplay.Character.Feet;

/// <summary>The phases <see cref="BlendSpaceFile.Footsteps"/>: the start of each foot's plant, named by its side, except one at the clip's start that goes on from its end.</summary>
public sealed class FootstepPhases : ClipPhases
{
    public override void Measure(Clip clip, List<PhaseMarker> markers)
    {
        IReadOnlyList<ClipFootstep> steps = ClipFootsteps.Measure(clip);
        double nearEnd = clip.Duration - (0.5 / clip.FrameRate);
        foreach (ClipFootstep step in steps)
        {
            bool goesOn = false;
            if (step.Start <= 0)
            {
                for (int other = 0; other < steps.Count; other++)
                {
                    ClipFootstep otherStep = steps[other];
                    bool same = otherStep.Side == step.Side && otherStep.Start == step.Start && otherStep.End == step.End;
                    goesOn |= !same && otherStep.Side == step.Side && otherStep.End >= nearEnd;
                }
            }

            if (!goesOn)
            {
                markers.Add(new PhaseMarker(step.Side, (float)step.Start));
            }
        }
    }
}
