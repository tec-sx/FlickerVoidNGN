using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.Elements.Tests.Templates;

/// <summary>Views and styles written in a test instead of on the disk.</summary>
public sealed class MemoryFiles : ViewFiles
{
    private readonly Dictionary<string, string> _files = new Dictionary<string, string>();

    public MemoryFiles With(string path, string text)
    {
        _files[path] = text;
        Forget();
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

    protected override void List(List<string> paths)
    {
        paths.AddRange(_files.Keys);
    }
}
