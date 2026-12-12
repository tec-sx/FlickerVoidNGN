namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>Where a project sits: its layer, and for kit material the kit it will move into.</summary>
public sealed record ProjectPlace(string Layer, string? Kit);
