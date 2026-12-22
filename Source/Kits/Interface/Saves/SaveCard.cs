using System.ComponentModel;
using Noesis;
using Straylight.Engine.Managers.Graphics.Rendering.Post;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Saves;

namespace Straylight.Kits.Interface.Saves;

/// <summary>
/// A card of the SAVES page, kept and filled in place: a save's picture, its chip (its slot or kind), when it was written, where and
/// what it is about, and its time played, or a slot nothing is saved in yet. Checking it, as its radio button does, chooses it; Take loads or
/// saves, as the page's button does.
/// </summary>
public sealed class SaveCard : Model
{
    private static readonly PropertyChangedEventArgs AllChanged = new PropertyChangedEventArgs(string.Empty);
    private static readonly PropertyChangedEventArgs ChosenChanged = new PropertyChangedEventArgs(nameof(IsChosen));

    private readonly SavesContent _page;
    private bool _chosen;

    public SaveCard(SavesContent page)
    {
        _page = page;
        TakeCommand = new UICommand(Take);
    }

    public UICommand TakeCommand { get; }

    public string Slot { get; private set; } = string.Empty;

    /// <summary>The save in it; Written is default when the slot is empty.</summary>
    public SaveInfo Save { get; private set; }

    public bool IsShown { get; private set; }

    public bool IsEmpty { get; private set; }

    public string Chip { get; private set; } = string.Empty;

    public string When { get; private set; } = string.Empty;

    public string Title { get; private set; } = string.Empty;

    public string Line { get; private set; } = string.Empty;

    public string Played { get; private set; } = string.Empty;

    /// <summary>What the player saw as it was written; null when the save has no picture.</summary>
    public ImageSource? Picture { get; private set; }

    /// <summary>Whether it is the card chosen; checking it, as its radio button does, chooses it.</summary>
    public bool IsChosen
    {
        get
        {
            return _chosen;
        }
        set
        {
            if (value && !_chosen)
            {
                _page.Choose(this);
            }
        }
    }

    public void Fill(string slot, SaveInfo save, bool empty, string chip, string when, string title, string line, string played, SmallPicture? picture)
    {
        Slot = slot;
        Save = save;
        IsEmpty = empty;
        Chip = chip;
        When = when;
        Title = title;
        Line = line;
        Played = played;
        Picture = null;
        if (picture is not null)
        {
            Picture = BitmapSource.Create(picture.Width, picture.Height, 96, 96, picture.Pixels, picture.Width * 3, BitmapSource.Format.RGB8);
        }

        IsShown = true;
        Notify(AllChanged);
    }

    public void Hide()
    {
        Slot = string.Empty;
        Save = default;
        IsShown = false;
        _chosen = false;
        Notify(AllChanged);
    }

    public void SetChosen(bool chosen)
    {
        Set(ref _chosen, chosen, ChosenChanged);
    }

    private void Take()
    {
        _page.Take(this);
    }
}
