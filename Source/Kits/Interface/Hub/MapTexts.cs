using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Hub;

/// <summary>The words of the MAP page.</summary>
public sealed class MapTexts
{
    public MapTexts(TextManager texts)
    {
        North = texts.Get(in InterfaceTexts.North);
        Tracked = texts.Get(in InterfaceTexts.Tracked);
        Away = texts.Get(in InterfaceTexts.Away);
        Place = texts.Get(in InterfaceTexts.Place);
    }

    public string North { get; }

    public string Tracked { get; }

    public string Away { get; }

    public string Place { get; }
}
