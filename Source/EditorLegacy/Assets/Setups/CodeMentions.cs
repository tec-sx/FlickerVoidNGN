namespace FlickerVoid.EditorLegacy.Assets.Setups;

/// <summary>Finds the project's C# files that name a motion as a string, for the motion map's Asked for by.</summary>
public sealed class CodeMentions(string? codeFolder)
{
    /// <summary>The names, without folders or extension, of the code files holding the motion's name in quotes.</summary>
    public IReadOnlyList<string> Find(string motion)
    {
        if (codeFolder is null || motion.Length == 0 || !Directory.Exists(codeFolder))
        {
            return [];
        }

        string quoted = $"\"{motion}\"";
        List<string> found = [];
        foreach (string file in Directory.EnumerateFiles(codeFolder, "*.cs", SearchOption.AllDirectories))
        {
            if (IsBuildOutput(file))
            {
                continue;
            }

            string text = File.ReadAllText(file);
            if (text.Contains(quoted, StringComparison.Ordinal))
            {
                found.Add(Path.GetFileNameWithoutExtension(file));
            }
        }

        found.Sort(StringComparer.Ordinal);
        return found;
    }

    private static bool IsBuildOutput(string file)
    {
        string separator = Path.DirectorySeparatorChar.ToString();
        return file.Contains($"{separator}bin{separator}", StringComparison.Ordinal) || file.Contains($"{separator}obj{separator}", StringComparison.Ordinal);
    }
}
