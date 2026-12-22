using System;
using System.IO;

namespace Straylight.Engine.Services.Common;

/// <summary>The folders programs keep in the user's local application data, under <c>Straylight</c>: logs, caches, a game's saves.</summary>
public static class UserFolder
{
    /// <summary>The full path of a folder of a program or of a kind of file, such as <c>("Bleeders", "Saves")</c>; it is not made.</summary>
    public static string Get(string owner, string name)
    {
        string data = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        if (data.Length == 0)
        {
            data = Path.GetTempPath();
        }

        string full = Path.GetFullPath(data);
        return Path.Combine(full, "Straylight", owner, name);
    }
}
