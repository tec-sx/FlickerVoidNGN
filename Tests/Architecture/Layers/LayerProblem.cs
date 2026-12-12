namespace FlickerVoid.Architecture.Tests.Layers;

/// <summary>One problem the layer check found, with the project, the reference when there is one, and what to do.</summary>
public sealed record LayerProblem(LayerProblemKind Kind, string Project, string? Reference, string Message);
