using System.Collections.Generic;
using System.IO;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// A place files come from: a folder today, a pack file later. Paths are relative, with forward slashes, already checked by the
/// Resource Manager. One call opens a whole file.
/// </summary>
public interface IFileSource
{
    string Name { get; }

    bool CanWrite { get; }

    bool Exists(string path);

    /// <summary>Throws <see cref="FileNotFoundException"/> when the file is not here.</summary>
    Stream OpenRead(string path);

    /// <summary>Adds the paths of the files under the folder, in its subfolders too, that match the pattern, such as "*.slmood".</summary>
    void List(string folder, string pattern, List<string> paths);

    /// <summary>
    /// Opens a file to write, in folders made as needed. What is written takes the file's place only when the stream is handed to
    /// <see cref="CloseWrite"/> as whole; until then, and when it is closed any other way, the file is as it was.
    /// </summary>
    Stream OpenWrite(string path);

    /// <summary>
    /// Closes a stream <see cref="OpenWrite"/> gave. Whole, what was written becomes the file in one step; not whole (the writer
    /// threw half way), it is thrown away and the file stays as it was.
    /// </summary>
    void CloseWrite(Stream file, bool whole);

    void CreateFolder(string path);

    /// <summary>Deletes a file or a whole folder.</summary>
    void Delete(string path);

    /// <summary>Moves or renames a file or a whole folder.</summary>
    void Move(string path, string newPath);

    /// <summary>Where the file is on disk, or null when the source is not a folder.</summary>
    string? GetFullPath(string path);

    /// <summary>At the start of a frame: adds the paths of files changed on disk since the last call, once their writes have settled.</summary>
    void CollectChanges(List<string> changed);
}
