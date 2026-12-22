using System.Numerics;
using Straylight.Engine.Managers.Graphics.Rendering.Sky;

using Straylight.Engine.Managers.Graphics.Scene;

namespace Straylight.Engine.Managers.Graphics.Tests.Rendering.Sky;

/// <summary>A table of one fog volume, 4 by 2 by 6 units, at a place, and its record as the fog kernels read it.</summary>
internal sealed class GpuFogVolumeTestsBuilder
{
    private readonly FogVolumes _volumes = new FogVolumes();

    public FogVolume Volume = FogVolume.Default();

    public GpuFogVolume Record(Vector3 place, Vector3 windTravel)
    {
        Volume.Size = new Vector3(4, 2, 6);
        int row = _volumes.Add(place, Quaternion.Identity, in Volume);
        return GpuFogVolume.From(_volumes, row, windTravel);
    }
}
