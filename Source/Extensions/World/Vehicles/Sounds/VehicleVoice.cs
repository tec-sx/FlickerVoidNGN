using Straylight.Engine.Sound;
using Straylight.Framework.Entities;

namespace Straylight.Extensions.Vehicles.Sounds;

/// <summary>One loop of a vehicle whose engine runs: the entity it sounds from, and the pitch its voice was last given.</summary>
internal struct VehicleVoice
{
    public Entity Entity;
    public VoiceHandle Handle;
    public float Pitch;
}
