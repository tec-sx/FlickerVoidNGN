using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Framework.Elements.Models;

namespace Straylight.Kits.Interface.Saves;

/// <summary>
/// A card of the SAVES page, kept and filled in place: a save's picture, its chip (its slot or kind), when it was written, where and
/// what it is about, and its time played, or a slot nothing is saved in yet.
/// </summary>
public sealed partial class SaveCard : ViewModel
{
    private readonly SavesContent _page;
    private bool _chosen;

    public SaveCard(SavesContent page)
    {
        _page = page;
    }

    public string Slot { get; private set; } = string.Empty;

    public bool IsShown { get; private set; }

    /// <summary>Whether nothing is saved in its slot yet.</summary>
    public bool IsEmpty { get; private set; }

    public string Chip { get; private set; } = string.Empty;

    public string When { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Line { get; private set; } = string.Empty;

    public string Played { get; private set; } = string.Empty;

    /// <summary>What the player saw as it was written; null when the save has no picture.</summary>
    public SmallPicture? Picture { get; private set; }

    /// <summary>Whether it is the card the page's buttons act on.</summary>
    public bool IsChosen
    {
        get
        {
            return _chosen;
        }
        internal set
        {
            Set(ref _chosen, value);
        }
    }

    /// <summary>Loads from it or saves in it, as the page's button does.</summary>
    public void Take()
    {
        _page.Take(this);
    }

    public void Fill(string slot, bool empty, string chip, string when, string title, string line, string played, SmallPicture? picture)
    {
        Slot = slot;
        IsEmpty = empty;
        Chip = chip;
        When = when;
        Title = title;
        Line = line;
        Played = played;
        Picture = picture;
        IsShown = true;
        Changed();
    }

    public void Hide()
    {
        Slot = string.Empty;
        IsShown = false;
        _chosen = false;
        Changed();
    }
}
