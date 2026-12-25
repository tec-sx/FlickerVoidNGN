using System.Globalization;
using Hexa.NET.ImGui;
using Straylight.Framework.UI;

namespace Straylight.Extensions.Debug;

/// <summary>A line of a view's file, by its path and number, which a click opens where it is written.</summary>
internal static class PlaceLink
{
    public static void Draw(UIManager ui, SourceOpener opener, string path, int line)
    {
        string place = path + ":" + line.ToString(CultureInfo.InvariantCulture);
        string? source = ui.FindSource(path);
        if (source is null)
        {
            // Inside an assembly alone, as in a release.
            ImGui.TextDisabled(place);
            return;
        }

        if (ImGui.TextLink(place))
        {
            opener.Open(source, line);
        }
    }
}
