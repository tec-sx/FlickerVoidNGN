namespace FlickerVoid.EditorLegacy.Core.Inspector;

/// <summary>
/// The content paths of the files ending in one of the extensions, for fields that name a content file; with a data type, only
/// the <c>.fvdata</c> files holding that type.
/// </summary>
public delegate IReadOnlyList<string> FindContentFiles(IReadOnlyList<string> extensions, string? dataType = null, string? kind = null);
