using System;
using System.Collections.Generic;

namespace Straylight.Engine.Services.Resources;

/// <summary>Paths as the Resource Manager keeps them: relative, forward slashes, never leading outside.</summary>
internal static class ResourcePath
{
    /// <summary>Compares paths as the file system does: ignoring case on Windows.</summary>
    public static readonly StringComparer Comparer = CreateComparer();

    /// <summary>The path in its one form; throws for a path that leads outside, such as "../Secrets.txt" or a rooted one.</summary>
    public static string Normalize(string path)
    {
        if (IsNormal(path))
        {
            return path;
        }

        string slashed = path.Replace('\\', '/');
        string[] parts = slashed.Split('/', StringSplitOptions.RemoveEmptyEntries);
        List<string> kept = new List<string>(parts.Length);
        foreach (string part in parts)
        {
            if (part == ".")
            {
                continue;
            }

            if (part == "..")
            {
                if (kept.Count == 0)
                {
                    throw new ArgumentException(path + " leads outside the engine's files.", nameof(path));
                }

                kept.RemoveAt(kept.Count - 1);
                continue;
            }

            kept.Add(part);
        }

        if (slashed.StartsWith('/') || (slashed.Length > 1 && slashed[1] == ':'))
        {
            throw new ArgumentException(path + " is rooted; give a path relative to the engine's files.", nameof(path));
        }

        return string.Join('/', kept);
    }

    private static bool IsNormal(string path)
    {
        if (path.Length == 0 || path[0] == '/' || path[0] == '.' || path.Contains('\\') || path.Contains(':'))
        {
            return false;
        }

        if (path.Contains("//", StringComparison.Ordinal) || path.Contains("/.", StringComparison.Ordinal) || path.EndsWith('/'))
        {
            return false;
        }

        return true;
    }

    private static StringComparer CreateComparer()
    {
        if (OperatingSystem.IsWindows())
        {
            return StringComparer.OrdinalIgnoreCase;
        }

        return StringComparer.Ordinal;
    }
}
