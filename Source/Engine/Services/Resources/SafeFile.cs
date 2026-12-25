using System;
using System.IO;
using System.Text;
using System.Threading;

namespace Straylight.Engine.Services.Resources;

/// <summary>
/// Writes a file so that a crash, a full disk or a power cut leaves either the old file or the new one, never a cut-off one: the
/// bytes go into a file beside it, are flushed to the disk, and that file is renamed over the old one, one step for the file system.
/// </summary>
public static class SafeFile
{
    /// <summary>What the file written beside ends in, after the file's whole name.</summary>
    public const string TempExtension = ".tmp";

    // Another program that holds the file for a moment (a virus scanner, an editor reading it) refuses the rename, so it is tried
    // a few times before the failure is thrown.
    private const int Tries = 4;
    private const int WaitMilliseconds = 50;

    private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

    /// <summary>Where a file's new contents are written before they take its place.</summary>
    public static string GetTempPath(string fullPath)
    {
        return fullPath + TempExtension;
    }

    /// <summary>Writes the whole file; when it throws, the file is as it was.</summary>
    public static void Write(string fullPath, ReadOnlySpan<byte> bytes)
    {
        string temp = GetTempPath(fullPath);
        Write(fullPath, temp, bytes);
    }

    /// <summary>
    /// Writes the whole file through a file beside it of the caller's naming, for a file several programs may write at once, each
    /// through a name of its own; when it throws, the file is as it was.
    /// </summary>
    public static void Write(string fullPath, string temp, ReadOnlySpan<byte> bytes)
    {
        FileStream file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None);
        bool whole = false;
        try
        {
            file.Write(bytes);
            file.Flush(true);
            whole = true;
        }
        finally
        {
            file.Dispose();
            if (!whole)
            {
                Discard(temp);
            }
        }

        Replace(temp, fullPath);
    }

    /// <summary>Writes the text as UTF-8 without a byte order mark, as <see cref="Write"/> does.</summary>
    public static void WriteText(string fullPath, string text)
    {
        byte[] bytes = Utf8.GetBytes(text);
        Write(fullPath, bytes);
    }

    /// <summary>Renames the file written beside over the file; when it cannot, removes the one beside and throws.</summary>
    public static void Replace(string temp, string fullPath)
    {
        int tries = 1;
        while (true)
        {
            try
            {
                File.Move(temp, fullPath, true);
                return;
            }
            catch (IOException)
            {
                if (tries >= Tries)
                {
                    Discard(temp);
                    throw;
                }
            }
            catch (UnauthorizedAccessException)
            {
                if (tries >= Tries)
                {
                    Discard(temp);
                    throw;
                }
            }

            tries++;
            Thread.Sleep(WaitMilliseconds);
        }
    }

    /// <summary>Removes a file written beside that will not take its file's place; a failure to remove it is left, as the next write there replaces it.</summary>
    public static void Discard(string temp)
    {
        try
        {
            File.Delete(temp);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
