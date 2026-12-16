using System;
using System.IO;

namespace Straylight.Editor.Tests.Projects;

/// <summary>A folder of its own for each test's project files, deleted after.</summary>
public sealed class EditorProjectTestsBuilder : IDisposable
{
    public readonly string Folder;

    public EditorProjectTestsBuilder()
    {
        Folder = Path.Combine(Path.GetTempPath(), "straylight-editor-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Folder);
    }

    public string WithFile(string name, string text)
    {
        string path = Path.Combine(Folder, name);
        File.WriteAllText(path, text);
        return path;
    }

    public void Dispose()
    {
        Directory.Delete(Folder, true);
    }
}
