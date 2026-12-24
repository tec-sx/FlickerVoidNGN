using System;
using System.Collections.Generic;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Tools.ViewGenerator;

/// <summary>The views and styles a project hands the compiler, by their paths in the folder <c>Views</c> they lie in.</summary>
internal sealed class CompilerFiles : ViewFiles
{
    private const string Folder = "/Views/";

    private readonly Dictionary<string, AdditionalText> _files = new Dictionary<string, AdditionalText>(StringComparer.Ordinal);
    private readonly CancellationToken _cancellation;

    public CompilerFiles(List<AdditionalText> files, CancellationToken cancellation)
    {
        _cancellation = cancellation;
        for (int i = 0; i < files.Count; i++)
        {
            // The project's own come after those of the code it uses, and stand in for them.
            string path = GetPath(files[i].Path);
            _files[path] = files[i];
        }
    }

    public override string? ReadText(string path)
    {
        AdditionalText? file;
        if (!_files.TryGetValue(path, out file))
        {
            return null;
        }

        SourceText? text = file.GetText(_cancellation);
        if (text == null)
        {
            return null;
        }

        return text.ToString();
    }

    public override byte[]? ReadBytes(string path)
    {
        return null;
    }

    /// <summary>Where on the disk a file lies.</summary>
    public string GetFullPath(string path)
    {
        AdditionalText? file;
        if (_files.TryGetValue(path, out file))
        {
            return file.Path;
        }

        return path;
    }

    protected override void List(List<string> paths)
    {
        paths.AddRange(_files.Keys);
    }

    private static string GetPath(string full)
    {
        string path = full.Replace('\\', '/');
        int folder = path.LastIndexOf(Folder, StringComparison.Ordinal);
        if (folder < 0)
        {
            return path;
        }

        return path.Substring(folder + Folder.Length);
    }
}
