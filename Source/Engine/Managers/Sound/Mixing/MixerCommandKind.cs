namespace Straylight.Engine.Managers.Sound.Mixing;

/// <summary>What a <see cref="MixerCommand"/> asks of the mixer.</summary>
internal enum MixerCommandKind : byte
{
    Play,
    SetVoice,
    SetDirection,
    SetPitch,
    Stop,
    StopAt,
    SetBus,
    PauseBus,
    SetReverb,
    SetLimiter,
}
