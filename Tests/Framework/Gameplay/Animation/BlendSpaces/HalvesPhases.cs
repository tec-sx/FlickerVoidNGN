using System.Collections.Generic;
using Straylight.Framework.Gameplay.Animation.BlendSpaces;
using Straylight.Framework.Gameplay.Animation.Clips;

namespace Straylight.Framework.Gameplay.Animation.Tests.BlendSpaces;

/// <summary>A way to find a clip's phases for the tests, as an extension writes one: A at a fifth of the clip, B at seven tenths.</summary>
internal sealed class HalvesPhases : ClipPhases
{
    public const string Name = "Halves";

    public override void Measure(Clip clip, List<PhaseMarker> markers)
    {
        markers.Add(new PhaseMarker("A", 0.2f * clip.Duration));
        markers.Add(new PhaseMarker("B", 0.7f * clip.Duration));
    }
}
