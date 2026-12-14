namespace FlickerVoid.EngineLegacy.Animation.Logic;

/// <summary>How the character was measured to move this frame: its speed along the ground, the degrees from ahead it goes and the degrees a second it turns.</summary>
internal readonly record struct MeasuredMotion(float Speed, float Direction, float TurnRate);
