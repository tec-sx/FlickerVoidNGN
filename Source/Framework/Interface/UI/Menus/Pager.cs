using System;
using System.ComponentModel;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// A long list shown a page at a time, the pages going round: the page shown, of how many, and where it starts in the list. A
/// change of the list's length keeps the page shown while the list still reaches it.
/// </summary>
public sealed class Pager : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs PageChanged = new PropertyChangedEventArgs(nameof(Page));
    private static readonly PropertyChangedEventArgs NumberChanged = new PropertyChangedEventArgs(nameof(PageNumber));
    private static readonly PropertyChangedEventArgs CountChanged = new PropertyChangedEventArgs(nameof(PageCount));
    private static readonly PropertyChangedEventArgs PagesChanged = new PropertyChangedEventArgs(nameof(HasPages));

    /// <summary>Items a page.</summary>
    public readonly int PageSize;

    public readonly UICommand NextCommand;
    public readonly UICommand PreviousCommand;

    private int _count;
    private int _page;
    private int _pageCount = 1;

    public Pager(int pageSize)
    {
        if (pageSize < 1)
        {
            throw new ArgumentOutOfRangeException(nameof(pageSize), "A page holds at least one item.");
        }

        PageSize = pageSize;
        NextCommand = new UICommand(Next);
        PreviousCommand = new UICommand(Previous);
        NextCommand.IsEnabled = false;
        PreviousCommand.IsEnabled = false;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>Raised when the page shown changed, so the list fills it.</summary>
    public event Action? Turned;

    /// <summary>The list's length.</summary>
    public int Count
    {
        get
        {
            return _count;
        }
        set
        {
            if (value < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(value));
            }

            _count = value;
            int pages = Math.Max(1, (value + PageSize - 1) / PageSize);
            if (pages != _pageCount)
            {
                bool had = _pageCount > 1;
                _pageCount = pages;
                PropertyChanged?.Invoke(this, CountChanged);
                if (had != (pages > 1))
                {
                    NextCommand.IsEnabled = pages > 1;
                    PreviousCommand.IsEnabled = pages > 1;
                    PropertyChanged?.Invoke(this, PagesChanged);
                }
            }

            Turn(_page);
        }
    }

    /// <summary>The page shown, from 0; set past the last, it is the last.</summary>
    public int Page
    {
        get
        {
            return _page;
        }
        set
        {
            Turn(value);
        }
    }

    /// <summary>The page shown, from 1, as the player reads it.</summary>
    public int PageNumber
    {
        get
        {
            return _page + 1;
        }
    }

    public int PageCount
    {
        get
        {
            return _pageCount;
        }
    }

    /// <summary>Whether there is more than one page, so arrows show.</summary>
    public bool HasPages
    {
        get
        {
            return _pageCount > 1;
        }
    }

    /// <summary>Where the page shown starts in the list.</summary>
    public int First
    {
        get
        {
            return _page * PageSize;
        }
    }

    /// <summary>The page after, the first after the last.</summary>
    public void Next()
    {
        Turn((_page + 1) % _pageCount);
    }

    /// <summary>The page before, the last before the first.</summary>
    public void Previous()
    {
        Turn((_page + _pageCount - 1) % _pageCount);
    }

    private void Turn(int page)
    {
        int clamped = Math.Clamp(page, 0, _pageCount - 1);
        if (clamped == _page)
        {
            return;
        }

        _page = clamped;
        PropertyChanged?.Invoke(this, PageChanged);
        PropertyChanged?.Invoke(this, NumberChanged);
        Turned?.Invoke();
    }
}
