namespace Straylight.Tools.Project;

/// <summary>Copies a folder with one name in it replaced by another, in the files' own names and in what they say.</summary>
public static class RenamedCopy
{
    private static readonly string[] TextTypes = new string[] { ".cs", ".slview", ".xml", ".csproj", ".props", ".slproject" };

    /// <summary>Writes the copy; a file of a type that isn't code or a project's text is copied as it is.</summary>
    public static void Write(string source, string target, string name, string newName)
    {
        foreach (string file in Directory.EnumerateFiles(source, "*", SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(source, file);
            string renamed = relative.Replace(name, newName, StringComparison.Ordinal);
            string written = Path.Combine(target, renamed);
            Directory.CreateDirectory(Path.GetDirectoryName(written)!);
            string type = Path.GetExtension(file);
            if (Array.IndexOf(TextTypes, type) < 0)
            {
                File.Copy(file, written);
                continue;
            }

            string text = File.ReadAllText(file);
            File.WriteAllText(written, text.Replace(name, newName, StringComparison.Ordinal));
        }
    }
}
