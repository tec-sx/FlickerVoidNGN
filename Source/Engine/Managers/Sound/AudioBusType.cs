namespace Straylight.Engine.Managers.Sound;

/// <summary>The groups voices are mixed in, each with its own gain and filter, all under <see cref="Master"/>.</summary>
public enum AudioBusType : byte
{
    Master,
    Music,
    Ambience,
    Effects,
    Dialogue,
    Interface,
}
