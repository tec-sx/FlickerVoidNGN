namespace FlickerVoid.EngineLegacy.Animation.Clips;

/// <summary>A clip's event passed while a character played it: its name, the clip's, and how far into the update it was reached.</summary>
public readonly record struct PassedClipEvent(string Name, string Clip, float Delay);
