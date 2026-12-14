using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>Finds the character whose clips folder holds a clip or blend space, so opening one opens its character.</summary>
public static class CharacterFinder
{
    /// <summary>The path of the first character, by path, whose clips folder holds the file; null when none does.</summary>
    public static string? FindFor(UnsavedContent content, string path)
    {
        string root = content.RootDirectory;
        if (!Directory.Exists(root))
        {
            return null;
        }

        List<string> characters = [];
        foreach (string fullPath in Directory.EnumerateFiles(root, "*" + CharacterFile.Extension, SearchOption.AllDirectories))
        {
            string relative = Path.GetRelativePath(root, fullPath);
            string named = relative.Replace('\\', '/');
            characters.Add(named);
        }

        characters.Sort(StringComparer.Ordinal);
        foreach (string character in characters)
        {
            if (Holds(content, character, path))
            {
                return character;
            }
        }

        return null;
    }

    private static bool Holds(UnsavedContent content, string character, string path)
    {
        CharacterDocument document;
        try
        {
            document = new CharacterDocument(content, character);
        }
        catch (Exception exception) when (exception is InvalidDataException or IOException or UnauthorizedAccessException)
        {
            return false;
        }

        string clips = CharacterToolViewModel.FindClips(document);
        string folder = clips.TrimEnd('/') + "/";
        return path.StartsWith(folder, StringComparison.OrdinalIgnoreCase);
    }
}
