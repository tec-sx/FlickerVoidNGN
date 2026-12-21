namespace FlickerVoid.Tools.Builder;

/// <summary>Converts between full paths and the forward-slash paths under a folder that the build cache and reports use.</summary>
public static class AssetPaths
{
    public static string ToFullPath(string directory, string path)
    {
        string fullPath = Path.GetFullPath(path, directory);
        ToRelativePath(directory, fullPath);
        return fullPath;
    }

    /// <summary>Returns <paramref name="fullPath"/> under <paramref name="directory"/>; a path outside it throws.</summary>
    public static string ToRelativePath(string directory, string fullPath)
    {
        string relativePath = Path.GetRelativePath(directory, fullPath);
        bool outside = relativePath == ".." || relativePath.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        if (outside || Path.IsPathRooted(relativePath))
        {
            throw new InvalidDataException($"{fullPath} is outside {directory}.");
        }

        return relativePath.Replace(Path.DirectorySeparatorChar, '/');
    }

    /// <summary>
    /// Throws when <paramref name="path"/> under <paramref name="directory"/> names a file or folder in another case than its
    /// name on disk, which Windows opens and Linux does not find; a path naming nothing is left to its reader.
    /// </summary>
    public static void CheckCase(string directory, string path)
    {
        string[] names = path.Split('/', '\\');
        string folder = directory;
        string found = string.Empty;
        bool differs = false;
        for (int index = 0; index < names.Length; index++)
        {
            string name = names[index];
            string onDisk = name;
            if (name.Length > 0 && name != "." && name != "..")
            {
                onDisk = FindName(folder, name);
                if (onDisk.Length == 0)
                {
                    return;
                }
            }

            differs |= !string.Equals(onDisk, name, StringComparison.Ordinal);
            found = index == 0 ? onDisk : found + "/" + onDisk;
            folder = Path.Combine(folder, onDisk);
        }

        if (differs)
        {
            throw new InvalidDataException(path + " names " + found + " in another case, which Linux does not find.");
        }
    }

    private static string FindName(string folder, string name)
    {
        if (!Directory.Exists(folder))
        {
            return string.Empty;
        }

        string other = string.Empty;
        foreach (string entry in Directory.EnumerateFileSystemEntries(folder))
        {
            string entryName = Path.GetFileName(entry);
            if (string.Equals(entryName, name, StringComparison.Ordinal))
            {
                return entryName;
            }

            if (string.Equals(entryName, name, StringComparison.OrdinalIgnoreCase))
            {
                other = entryName;
            }
        }

        return other;
    }
}
