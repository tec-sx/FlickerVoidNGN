namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>A time a foot of a clip stays on the ground: which foot, from and to when, in seconds.</summary>
public readonly record struct ClipFootstep(string Side, double Start, double End);
