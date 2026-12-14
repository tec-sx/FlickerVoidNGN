namespace FlickerVoid.EditorLegacy.Assets.Models;

/// <summary>A file an import wrote, with what was at its path before: its bytes and where it came from, null for none.</summary>
internal sealed record ImportedFile(string Path, byte[]? Previous, string? PreviousSource);
