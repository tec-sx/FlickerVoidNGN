using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tests.Templates;

/// <summary>Views and styles written in a test instead of on the disk.</summary>
public sealed class MemoryFiles : ViewFiles
{
    private readonly Dictionary<string, string> _files = new Dictionary<string, string>();

    public MemoryFiles With(string path, string text)
    {
        _files[path] = text;
        return this;
    }

    public override string? ReadText(string path)
    {
        return _files.GetValueOrDefault(path);
    }

    public override byte[]? ReadBytes(string path)
    {
        string file = Path.Combine(AppContext.BaseDirectory, path);
        return File.Exists(file) ? File.ReadAllBytes(file) : null;
    }

    public override IReadOnlyList<string> GetViews()
    {
        return _files.Keys.Where(path => path.EndsWith(ViewExtension, StringComparison.Ordinal)).ToArray();
    }

    public override string? FindView(string tag, string usedIn)
    {
        return _files.Keys.FirstOrDefault(path => path == tag + ViewExtension || path.EndsWith("/" + tag + ViewExtension, StringComparison.Ordinal));
    }
}
