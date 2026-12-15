using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.BlendSpaces;

/// <summary>
/// A way to find the phases of a clip, such as its foot plants, which a blend space naming it in <see cref="BlendSpaceFile.Phases"/>
/// keeps its clips in step by; registered by name with <see cref="AnimationTypes.RegisterPhases"/>.
/// </summary>
public abstract class ClipPhases
{
    /// <summary>Adds the clip's markers in its seconds, in any order; markers of one name stand for the same moment in every clip.</summary>
    public abstract void Measure(Clip clip, List<PhaseMarker> markers);
}
