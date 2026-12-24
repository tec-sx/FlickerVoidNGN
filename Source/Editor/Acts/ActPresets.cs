using System.IO;
using System.Reflection;

namespace Straylight.Editor.Acts;

/// <summary>What a new act starts from: two who face each other and shake hands, which plays at once on any two people.</summary>
public static class ActPresets
{
    private const string Own = "Acts/Handshake.slact";

    /// <summary>What New writes.</summary>
    public static string WriteNew()
    {
        Assembly assembly = typeof(ActPresets).Assembly;
        using Stream stream = assembly.GetManifestResourceStream(Own)!;
        using StreamReader reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
