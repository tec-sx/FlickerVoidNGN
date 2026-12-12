namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>The layers a layer's projects may use, and whether its projects each belong to a kit.</summary>
public sealed record LayerRule(IReadOnlySet<string> Uses, bool HoldsKits);
