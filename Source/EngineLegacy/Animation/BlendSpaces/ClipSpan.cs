namespace FlickerVoid.EngineLegacy.Animation.BlendSpaces;

/// <summary>Where a blend space's clip plays over a step, in its seconds: from and to when, how far in all, and how often it passes its end.</summary>
internal readonly record struct ClipSpan(float From, float To, float Played, int Wraps);
