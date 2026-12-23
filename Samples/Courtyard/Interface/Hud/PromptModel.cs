using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Kits.Interface;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>What the player points at: its name, its kind and its offers, or the keys of driving while the player does, a fixed set of slots.</summary>
public sealed class PromptModel : Model
{
    private static readonly PropertyChangedEventArgs TitleChanged = new PropertyChangedEventArgs(nameof(Title));
    private static readonly PropertyChangedEventArgs KindChanged = new PropertyChangedEventArgs(nameof(Kind));

    // One for each action of driving; a thing has fewer offers.
    private const int Slots = 7;

    private readonly List<PromptOffer> _offers = new List<PromptOffer>();
    private string _title = string.Empty;
    private string _kind = string.Empty;

    public PromptModel()
    {
        for (int i = 0; i < Slots; i++)
        {
            _offers.Add(new PromptOffer());
        }
    }

    public string Title
    {
        get
        {
            return _title;
        }
    }

    public string Kind
    {
        get
        {
            return _kind;
        }
    }

    public List<PromptOffer> Offers
    {
        get
        {
            return _offers;
        }
    }

    internal void Show(string title, string kind)
    {
        Set(ref _title, title, TitleChanged);
        Set(ref _kind, kind, KindChanged);
    }
}
