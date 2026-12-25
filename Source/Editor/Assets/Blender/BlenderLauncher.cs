using System.ComponentModel;
using System.Diagnostics;

namespace Straylight.Editor.Assets.Blender;

/// <summary>Starts Blender as a process of its own.</summary>
public sealed class BlenderLauncher : IBlenderLauncher
{
    public bool Launch(string blender, IReadOnlyList<string> arguments)
    {
        ProcessStartInfo start = new ProcessStartInfo(blender);
        start.UseShellExecute = false;
        for (int index = 0; index < arguments.Count; index++)
        {
            start.ArgumentList.Add(arguments[index]);
        }

        try
        {
            using Process? process = Process.Start(start);
            return process is not null;
        }
        catch (Exception exception) when (exception is Win32Exception or InvalidOperationException or IOException)
        {
            return false;
        }
    }
}
