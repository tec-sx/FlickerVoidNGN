namespace Straylight.Editor.Assets.Blender;

/// <summary>
/// Finds the Blender program: the one the <c>FLICKERVOID_BLENDER</c> environment variable names, else the one on the path, else the
/// newest under Blender's install folder (<c>Blender Foundation\Blender 5.3</c> on Windows).
/// </summary>
public static class BlenderLocator
{
    public const string Variable = "FLICKERVOID_BLENDER";

    public static string Program
    {
        get
        {
            if (OperatingSystem.IsWindows())
            {
                return "blender.exe";
            }

            return "blender";
        }
    }

    public static string? Find()
    {
        string? named = Environment.GetEnvironmentVariable(Variable);
        string path = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        string[] folders = path.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries);
        List<string> installs = new List<string>();
        if (OperatingSystem.IsWindows())
        {
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string foundation = Path.Combine(programs, "Blender Foundation");
            installs.Add(foundation);
        }

        return Find(named, folders, installs);
    }

    /// <summary>The program <paramref name="named"/> when it exists, else the first on the path, else the one in the last-named folder under an install root.</summary>
    public static string? Find(string? named, IReadOnlyList<string> pathFolders, IReadOnlyList<string> installRoots)
    {
        if (!string.IsNullOrEmpty(named) && File.Exists(named))
        {
            return named;
        }

        for (int index = 0; index < pathFolders.Count; index++)
        {
            string candidate = Path.Combine(pathFolders[index], Program);
            if (File.Exists(candidate))
            {
                return candidate;
            }
        }

        for (int index = 0; index < installRoots.Count; index++)
        {
            string root = installRoots[index];
            if (!Directory.Exists(root))
            {
                continue;
            }

            string[] folders = Directory.GetDirectories(root);
            Array.Sort(folders, StringComparer.OrdinalIgnoreCase);
            for (int folder = folders.Length - 1; folder >= 0; folder--)
            {
                string candidate = Path.Combine(folders[folder], Program);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }
}
