using System;
using System.Globalization;
using System.IO;
using Straylight.Engine.Graphics.Rendering.Post;
using Straylight.Framework;
using Straylight.Framework.Graphics.Views;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Saves;

/// <summary>
/// A section of the main menu's SAVES page, LOAD or SAVE: three cards to a page, kept and filled in place.
/// LOAD lists the saves there are, newest first, and SAVE the seven slots by hand, used or not. The card in focus is the one chosen,
/// which DELETE and LOAD or SAVE act on, as a click or Enter on a card does; deleting, saving over a save and loading in a game ask
/// first. Filled as it shows, and again when the saves write, load or fail.
/// </summary>
public sealed partial class SavesContent : MenuContent
{
    public const int CardsPerPage = 3;

    /// <summary>The slots the player saves in by hand, in the SAVE section's order.</summary>
    public static readonly string[] HandSlots = new string[] { "Save1", "Save2", "Save3", "Save4", "Save5", "Save6", "Save7" };

    private readonly Game _game;
    private readonly InterfaceKit _kit;

    // An empty slot's save has its slot alone, and was never written.
    private SaveInfo[] _saves = Array.Empty<SaveInfo>();
    private SaveCard? _chosen;
    private string _askedSlot = string.Empty;

    public SavesContent(Game game, InterfaceKit kit, bool saving)
    {
        _game = game;
        _kit = kit;
        IsSaving = saving;
        Cards = new SaveCard[CardsPerPage];
        for (int i = 0; i < Cards.Length; i++)
        {
            Cards[i] = new SaveCard(this);
        }

        Pager = new Pager(CardsPerPage);
        Pager.Turned += FillTurned;
        ActionLabel = SaveTexts.Load;
        if (saving)
        {
            ActionLabel = SaveTexts.Save;
        }
    }

    /// <summary>Whether it is the SAVE section rather than LOAD.</summary>
    public bool IsSaving { get; }

    /// <summary>The three cards of the page shown.</summary>
    public SaveCard[] Cards { get; }

    public LocalizedText ActionLabel { get; }

    /// <summary>The page of cards shown, of how many.</summary>
    public Pager Pager { get; }

    /// <summary>A line under the cards: that nothing is saved yet, or that the game can't be saved now; empty otherwise.</summary>
    public LocalizedText Note { get; private set; }

    /// <summary>The card the buttons act on: the one in focus last.</summary>
    public SaveCard? Chosen
    {
        get
        {
            return _chosen;
        }
        set
        {
            if (value is not null && value.IsShown)
            {
                Choose(value);
            }
        }
    }

    /// <summary>Whether there is something to load, or a slot the game can be saved in now.</summary>
    public bool CanTake
    {
        get
        {
            if (IsSaving)
            {
                return _chosen is not null && _game.Saves.CanSave;
            }

            return CanDelete;
        }
    }

    public bool CanDelete
    {
        get
        {
            return _chosen is not null && !_chosen.IsEmpty;
        }
    }

    public override void Show()
    {
        Fill();
    }

    public override void Refresh()
    {
        if (_game.Saves.Events.Length > 0)
        {
            Fill();
        }
    }

    /// <summary>Loads from the card or saves in it, as a click or Enter on it does, asking first where something would be lost.</summary>
    public void Take(SaveCard card)
    {
        if (!card.IsShown)
        {
            return;
        }

        Chosen = card;
        if (IsSaving)
        {
            SaveIn(card);
        }
        else
        {
            LoadFrom(card);
        }
    }

    /// <summary>Loads the card chosen, or saves in it.</summary>
    public void TakeChosen()
    {
        if (_chosen is not null)
        {
            Take(_chosen);
        }
    }

    /// <summary>Asks to delete the save chosen.</summary>
    public void Delete()
    {
        if (_chosen is null || _chosen.IsEmpty)
        {
            return;
        }

        _askedSlot = _chosen.Slot;
        string format = _game.Texts.Get(in SaveTexts.DeleteLine);
        string line = string.Format(CultureInfo.InvariantCulture, format, _chosen.Chip, _chosen.Title);
        LocalizedText detail = new LocalizedText(string.Empty, line, null);
        Ask(new Question(SaveTexts.DeleteAsk, detail, DeleteAsked, null, 0));
    }

    private void Choose(SaveCard? card)
    {
        _chosen = card;
        for (int i = 0; i < Cards.Length; i++)
        {
            Cards[i].IsChosen = Cards[i] == card;
        }

        Changed();
    }

    /// <summary>Lists the saves again, the slot chosen before chosen still.</summary>
    private void Fill()
    {
        int chosen = Pager.First;
        List();
        for (int i = 0; i < _saves.Length; i++)
        {
            if (_chosen is not null && string.Equals(_saves[i].Slot, _chosen.Slot, StringComparison.Ordinal))
            {
                chosen = i;
            }
        }

        Note = DescribeNote();
        Pager.Turned -= FillTurned;
        Pager.Count = _saves.Length;
        Pager.Page = chosen / CardsPerPage;
        Pager.Turned += FillTurned;
        FillPage(chosen % CardsPerPage);
    }

    private void FillTurned()
    {
        FillPage(0);
    }

    private void List()
    {
        SaveInfo[] listed = _game.Saves.List();
        if (!IsSaving)
        {
            _saves = listed;
            return;
        }

        _saves = new SaveInfo[HandSlots.Length];
        for (int hand = 0; hand < HandSlots.Length; hand++)
        {
            _saves[hand].Slot = HandSlots[hand];
            for (int i = 0; i < listed.Length; i++)
            {
                if (string.Equals(listed[i].Slot, HandSlots[hand], StringComparison.Ordinal))
                {
                    _saves[hand] = listed[i];
                }
            }
        }
    }

    /// <summary>Fills the cards of the page shown and chooses the one at a place, or the last there is before it.</summary>
    private void FillPage(int chosenPlace)
    {
        TextManager texts = _game.Texts;
        DateTime now = DateTime.Now;
        for (int place = 0; place < CardsPerPage; place++)
        {
            SaveCard card = Cards[place];
            int index = Pager.First + place;
            if (index >= _saves.Length)
            {
                card.Hide();
                continue;
            }

            SaveInfo save = _saves[index];
            string slot = save.Slot;
            bool used = save.Written != default;
            string chip = ChipOf(slot, save, used);
            if (!used)
            {
                string empty = texts.Get(in SaveTexts.Empty);
                string emptyLine = texts.Get(in SaveTexts.EmptyLine);
                card.Fill(slot, true, chip, string.Empty, empty, emptyLine, string.Empty, null);
                continue;
            }

            string when = DescribeWhen(save.Written, now);
            string title = DescribePlace(save);
            string line = save.About;
            string played = DescribePlayed(save.PlaySeconds);
            string whenShown = when.ToUpperInvariant();
            SmallPicture? picture = PictureSection.Find(_game.Saves, slot);
            card.Fill(slot, false, chip, whenShown, title, line, played, picture);
        }

        SaveCard? chosen = null;
        for (int place = 0; place <= chosenPlace; place++)
        {
            if (Cards[place].IsShown)
            {
                chosen = Cards[place];
            }
        }

        Choose(chosen);
    }

    private string ChipOf(string slot, SaveInfo save, bool used)
    {
        TextManager texts = _game.Texts;
        if (used && save.Kind == SaveKindType.Quick)
        {
            return texts.Get(in SaveTexts.Quick);
        }

        if (used && save.Kind == SaveKindType.Automatic)
        {
            return texts.Get(in SaveTexts.Automatic);
        }

        int hand = Array.IndexOf(HandSlots, slot);
        if (hand < 0)
        {
            return slot.ToUpperInvariant();
        }

        int number = hand + 1;
        string twoDigits = number.ToString("00", CultureInfo.InvariantCulture);
        string format = texts.Get(in SaveTexts.Numbered);
        return string.Format(CultureInfo.InvariantCulture, format, twoDigits);
    }

    private string DescribeWhen(DateTime written, DateTime now)
    {
        DateTime local = written.ToLocalTime();
        string time = local.ToString("HH:mm", CultureInfo.InvariantCulture);
        if (local.Date == now.Date)
        {
            string today = _game.Texts.Get(in SaveTexts.Today);
            return string.Format(CultureInfo.InvariantCulture, today, time);
        }

        DateTime yesterday = now.Date.AddDays(-1);
        if (local.Date == yesterday)
        {
            string format = _game.Texts.Get(in SaveTexts.Yesterday);
            return string.Format(CultureInfo.InvariantCulture, format, time);
        }

        return local.ToString("d MMM, HH:mm", CultureInfo.InvariantCulture);
    }

    // The place's shown name is the text "Scene.<file>.Name"; a scene without one shows its file's name.
    private string DescribePlace(SaveInfo save)
    {
        string file = Path.GetFileNameWithoutExtension(save.Scene);
        LocalizedText name = new LocalizedText("Scene." + file + ".Name", file, "The place's name, on a save's card.");
        string shown = _game.Texts.Get(in name);
        return shown.ToUpperInvariant();
    }

    private string DescribePlayed(double seconds)
    {
        TimeSpan played = TimeSpan.FromSeconds(seconds);
        int hours = (int)played.TotalHours;
        if (hours == 0)
        {
            string minutes = _game.Texts.Get(in SaveTexts.Minutes);
            return string.Format(CultureInfo.InvariantCulture, minutes, played.Minutes);
        }

        string format = _game.Texts.Get(in SaveTexts.HoursMinutes);
        return string.Format(CultureInfo.InvariantCulture, format, hours, played.Minutes);
    }

    private LocalizedText DescribeNote()
    {
        if (IsSaving && !_game.Saves.CanSave)
        {
            return SaveTexts.Blocked;
        }

        if (_saves.Length == 0)
        {
            return SaveTexts.NothingSaved;
        }

        return LocalizedText.Empty;
    }

    private void SaveIn(SaveCard card)
    {
        if (!_game.Saves.CanSave)
        {
            return;
        }

        _askedSlot = card.Slot;
        if (card.IsEmpty)
        {
            WriteAsked();
            return;
        }

        string format = _game.Texts.Get(in SaveTexts.OverwriteLine);
        string when = card.When.ToLowerInvariant();
        string line = string.Format(CultureInfo.InvariantCulture, format, card.Chip, card.Title, when);
        LocalizedText detail = new LocalizedText(string.Empty, line, null);
        Ask(new Question(SaveTexts.OverwriteAsk, detail, WriteAsked, null, 0));
    }

    private void LoadFrom(SaveCard card)
    {
        if (card.IsEmpty)
        {
            return;
        }

        _askedSlot = card.Slot;
        if (_kit.IsOnTitle)
        {
            LoadAsked();
            return;
        }

        Ask(new Question(SaveTexts.LoadAsk, SaveTexts.LoadLine, LoadAsked, null, 0));
    }

    private void WriteAsked()
    {
        _game.Saves.Write(_askedSlot, SaveKindType.Manual);
    }

    private void LoadAsked()
    {
        _kit.LoadSave(_askedSlot);
    }

    private void DeleteAsked()
    {
        _game.Saves.Delete(_askedSlot);
        Fill();
    }
}
