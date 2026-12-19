using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using Straylight.Framework;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Saves;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Saves;

/// <summary>
/// A section of the main menu's SAVES page, LOAD or SAVE, as the old game had it: three cards to a page, kept and filled in place.
/// LOAD lists the saves there are, newest first, and SAVE the seven slots by hand, used or not. The card in focus is the one chosen,
/// which DELETE and LOAD or SAVE act on, as a click or Enter on a card does; deleting, saving over a save and loading in a game ask
/// first. Filled as it shows, and again when the saves write, load or fail.
/// </summary>
public sealed class SavesContent : MenuContent
{
    public const int CardsPerPage = 3;
    public const int MostListed = 64;

    /// <summary>The slots the player saves in by hand, in the SAVE section's order.</summary>
    public static readonly string[] HandSlots = new string[] { "Save1", "Save2", "Save3", "Save4", "Save5", "Save6", "Save7" };

    private static readonly PropertyChangedEventArgs AllChanged = new PropertyChangedEventArgs(string.Empty);

    private readonly Game _game;
    private readonly InterfaceKit _kit;
    private readonly SaveInfo[] _listed = new SaveInfo[MostListed];
    private readonly string[] _slots = new string[MostListed];
    private readonly SaveInfo[] _saves = new SaveInfo[MostListed];
    private readonly bool[] _used = new bool[MostListed];
    private readonly UICommand _take;
    private readonly UICommand _delete;
    private readonly UICommand _next;
    private readonly UICommand _previous;
    private int _count;
    private int _page;
    private int _pageCount = 1;
    private string _askedSlot = string.Empty;

    public SavesContent(Game game, InterfaceKit kit, bool saving)
    {
        _game = game;
        _kit = kit;
        IsSaving = saving;
        TextManager texts = game.Texts;
        string played = texts.Get(in SaveTexts.Played);
        Cards = new SaveCard[CardsPerPage];
        for (int i = 0; i < Cards.Length; i++)
        {
            Cards[i] = new SaveCard(this, played);
        }

        _take = new UICommand(TakeChosen);
        _delete = new UICommand(DeleteChosen);
        _next = new UICommand(NextPage);
        _previous = new UICommand(PreviousPage);
        ActionLabel = texts.Get(in SaveTexts.Load);
        if (saving)
        {
            ActionLabel = texts.Get(in SaveTexts.Save);
        }

        DeleteLabel = texts.Get(in SaveTexts.Delete);
    }

    /// <summary>Whether it is the SAVE section rather than LOAD.</summary>
    public bool IsSaving { get; }

    /// <summary>The three cards of the page shown.</summary>
    public SaveCard[] Cards { get; }

    public string ActionLabel { get; }

    public string DeleteLabel { get; }

    /// <summary>The page shown of how many, between the arrows: 1 / 2.</summary>
    public string PageText { get; private set; } = string.Empty;

    public bool HasPages { get; private set; }

    public bool IsEmpty { get; private set; }

    /// <summary>A line under the cards: that nothing is saved yet, or that the game can't be saved now; empty otherwise.</summary>
    public string Note { get; private set; } = string.Empty;

    /// <summary>The card the buttons act on.</summary>
    public SaveCard? Chosen { get; private set; }

    /// <summary>The card in focus in the view, handed over by its focused item; it becomes the one chosen.</summary>
    public object? Focused
    {
        get
        {
            return Chosen;
        }
        set
        {
            SaveCard? card = value as SaveCard;
            if (card is not null && card.IsShown)
            {
                Choose(card);
            }
        }
    }

    public UICommand TakeChosenCommand
    {
        get
        {
            return _take;
        }
    }

    public UICommand DeleteChosenCommand
    {
        get
        {
            return _delete;
        }
    }

    public UICommand NextPageCommand
    {
        get
        {
            return _next;
        }
    }

    public UICommand PreviousPageCommand
    {
        get
        {
            return _previous;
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

    public void Choose(SaveCard card)
    {
        if (!card.IsShown)
        {
            return;
        }

        for (int i = 0; i < Cards.Length; i++)
        {
            Cards[i].SetChosen(Cards[i] == card);
        }

        Chosen = card;
        UpdateCommands();
        Notify(AllChanged);
    }

    /// <summary>Loads from the card or saves in it, as a click or Enter on it does, asking first where something would be lost.</summary>
    public void Take(SaveCard card)
    {
        if (!card.IsShown)
        {
            return;
        }

        Choose(card);
        if (IsSaving)
        {
            SaveIn(card);
        }
        else
        {
            LoadFrom(card);
        }
    }

    private void Fill()
    {
        string chosenSlot = string.Empty;
        if (Chosen is not null)
        {
            chosenSlot = Chosen.Slot;
        }

        List();
        _pageCount = Math.Max(1, (_count + CardsPerPage - 1) / CardsPerPage);
        HasPages = _pageCount > 1;
        IsEmpty = _count == 0;
        Note = DescribeNote();
        int page = Math.Clamp(_page, 0, _pageCount - 1);
        int place = 0;
        for (int i = 0; i < _count; i++)
        {
            if (string.Equals(_slots[i], chosenSlot, StringComparison.Ordinal))
            {
                page = i / CardsPerPage;
                place = i % CardsPerPage;
            }
        }

        FillPage(page, place);
    }

    private void List()
    {
        int listed = _game.Saves.List(_listed);
        _count = 0;
        if (!IsSaving)
        {
            for (int i = 0; i < listed; i++)
            {
                _slots[i] = _listed[i].Slot;
                _saves[i] = _listed[i];
                _used[i] = true;
            }

            _count = listed;
            return;
        }

        for (int hand = 0; hand < HandSlots.Length; hand++)
        {
            _slots[hand] = HandSlots[hand];
            _saves[hand] = default;
            _used[hand] = false;
            for (int i = 0; i < listed; i++)
            {
                if (string.Equals(_listed[i].Slot, HandSlots[hand], StringComparison.Ordinal))
                {
                    _saves[hand] = _listed[i];
                    _used[hand] = true;
                }
            }
        }

        _count = HandSlots.Length;
    }

    private void FillPage(int page, int chosenPlace)
    {
        TextManager texts = _game.Texts;
        _page = page;
        string shown = (page + 1).ToString(CultureInfo.InvariantCulture);
        string of = _pageCount.ToString(CultureInfo.InvariantCulture);
        PageText = shown + " / " + of;
        DateTime now = DateTime.Now;
        for (int place = 0; place < CardsPerPage; place++)
        {
            SaveCard card = Cards[place];
            int index = (page * CardsPerPage) + place;
            if (index >= _count)
            {
                card.Hide();
                continue;
            }

            string slot = _slots[index];
            SaveInfo save = _saves[index];
            string chip = ChipOf(slot, save, _used[index]);
            if (!_used[index])
            {
                string empty = texts.Get(in SaveTexts.Empty);
                string emptyLine = texts.Get(in SaveTexts.EmptyLine);
                card.Fill(slot, save, true, chip, string.Empty, empty, emptyLine, string.Empty);
                continue;
            }

            string when = DescribeWhen(save.Written, now);
            string title = DescribeTitle(save);
            string line = Path.GetFileNameWithoutExtension(save.Scene ?? string.Empty);
            string played = DescribePlayed(save.PlaySeconds);
            string whenShown = when.ToUpperInvariant();
            card.Fill(slot, save, false, chip, whenShown, title, line, played);
        }

        SaveCard? chosen = null;
        int last = Math.Min(chosenPlace, CardsPerPage - 1);
        for (int place = 0; place <= last; place++)
        {
            if (Cards[place].IsShown)
            {
                chosen = Cards[place];
            }
        }

        if (chosen is null)
        {
            Chosen = null;
            for (int i = 0; i < Cards.Length; i++)
            {
                Cards[i].SetChosen(false);
            }

            UpdateCommands();
            Notify(AllChanged);
            return;
        }

        Choose(chosen);
    }

    private void UpdateCommands()
    {
        SaveCard? card = Chosen;
        bool shown = card is not null && card.IsShown;
        bool used = shown && !card!.IsEmpty;
        _delete.IsEnabled = used;
        if (IsSaving)
        {
            _take.IsEnabled = shown && _game.Saves.CanSave;
        }
        else
        {
            _take.IsEnabled = used;
        }

        _next.IsEnabled = HasPages;
        _previous.IsEnabled = HasPages;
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

    private string DescribeTitle(SaveInfo save)
    {
        if (string.IsNullOrEmpty(save.About))
        {
            return _game.Texts.Get(in SaveTexts.Untitled);
        }

        return save.About.ToUpperInvariant();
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

    private string DescribeNote()
    {
        if (IsSaving)
        {
            if (!_game.Saves.CanSave)
            {
                return _game.Texts.Get(in SaveTexts.Blocked);
            }

            return string.Empty;
        }

        if (_count == 0)
        {
            return _game.Texts.Get(in SaveTexts.NothingSaved);
        }

        return string.Empty;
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

    private void TakeChosen()
    {
        if (Chosen is not null)
        {
            Take(Chosen);
        }
    }

    private void DeleteChosen()
    {
        SaveCard? card = Chosen;
        if (card is null || !card.IsShown || card.IsEmpty)
        {
            return;
        }

        _askedSlot = card.Slot;
        string format = _game.Texts.Get(in SaveTexts.DeleteLine);
        string line = string.Format(CultureInfo.InvariantCulture, format, card.Chip, card.Title);
        LocalizedText detail = new LocalizedText(string.Empty, line, null);
        Ask(new Question(SaveTexts.DeleteAsk, detail, DeleteAsked, null, 0));
    }

    private void NextPage()
    {
        int page = (_page + 1) % _pageCount;
        FillPage(page, 0);
    }

    private void PreviousPage()
    {
        int page = (_page + _pageCount - 1) % _pageCount;
        FillPage(page, 0);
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
