namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>A reference that crosses the layers today, kept until the step that removes it.</summary>
public sealed record KnownCrossing(string From, string To, string Reason);
