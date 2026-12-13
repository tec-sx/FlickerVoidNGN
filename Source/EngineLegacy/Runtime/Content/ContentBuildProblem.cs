namespace FlickerVoid.EngineLegacy.Runtime.Content;

/// <summary>A content file the watching builder could not build, by its content path, and why.</summary>
public sealed record ContentBuildProblem(string Path, string Message);
