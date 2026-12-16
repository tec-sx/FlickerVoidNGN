using Straylight.Framework.Texts;

namespace Straylight.Samples.Courtyard.Interface.Pages;

/// <summary>The words of the MAP page.</summary>
public sealed class MapTexts
{
    public MapTexts(TextManager texts)
    {
        North = texts.Get(in CourtyardTexts.North);
        Tracked = texts.Get(in CourtyardTexts.Tracked);
        Away = texts.Get(in CourtyardTexts.Away);
        Place = texts.Get(in CourtyardTexts.Place);
    }

    public string North { get; }

    public string Tracked { get; }

    public string Away { get; }

    public string Place { get; }
}
