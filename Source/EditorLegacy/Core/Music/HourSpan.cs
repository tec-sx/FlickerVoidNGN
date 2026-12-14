namespace FlickerVoid.EditorLegacy.Core.Music;

/// <summary>A span of the day's hours, from the hour it begins to the hour it ends.</summary>
public readonly record struct HourSpan(double On, double Off);
