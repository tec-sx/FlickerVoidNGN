using System.Text.Json;
using Straylight.Extensions.Water.Looks;

namespace Straylight.Extensions.Water.Tests.Waves;

/// <summary>The looks the waves are tried with: the ones that ship, and any written in a test.</summary>
internal static class WaterLooks
{
    public static WaterLook AsBuilt(string name)
    {
        string path = Path.Combine(AppContext.BaseDirectory, "Content", "Extensions", "Water", "Looks", name + WaterLook.Extension);
        return Read(File.ReadAllText(path));
    }

    public static WaterLook Read(string text)
    {
        using JsonDocument document = JsonDocument.Parse(text);
        return WaterLook.Read(document.RootElement, "Test.slwater", new List<string>());
    }
}
