using System;
using System.ComponentModel;
using Straylight.Framework.Interface.Input;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// What a menu's page, section or part shows: a view model the kit's view draws (a data template for its type), filled from the game
/// as it shows and kept up each frame while it does. One that throws is told and closed until it is shown again; the menu goes on.
/// </summary>
public abstract class MenuContent : INotifyPropertyChanged
{
    private Menu? _menu;
    private bool _shown;

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The menu showing it, or null while it is not shown.</summary>
    public Menu? Menu
    {
        get
        {
            return _menu;
        }
    }

    public bool IsShown
    {
        get
        {
            return _shown;
        }
    }

    /// <summary>Called as it shows: fill it from the game.</summary>
    public virtual void Show()
    {
    }

    /// <summary>Called as it hides.</summary>
    public virtual void Hide()
    {
    }

    /// <summary>Called each frame while it shows, after the menu read its actions: bring what changed up to date.</summary>
    public virtual void Refresh()
    {
    }

    /// <summary>Takes the menu's Back while it shows, such as to stop listening for a key; false lets the menu close.</summary>
    public virtual bool HandleBack()
    {
        return false;
    }

    /// <summary>Reads the actions only it takes while it shows and no question is asked, such as a key that resets a setting.</summary>
    public virtual void Read(ActionManager actions)
    {
    }

    /// <summary>Asks the menu showing it a question, such as before writing over a save; does nothing while it is not shown.</summary>
    public void Ask(Question question)
    {
        if (_menu is not null)
        {
            _menu.Ask(question);
        }
    }

    /// <summary>Tells the bindings a property changed; keep the arguments in a static field so telling makes nothing.</summary>
    protected void Notify(PropertyChangedEventArgs changed)
    {
        PropertyChanged?.Invoke(this, changed);
    }

    internal void Open(Menu menu)
    {
        _menu = menu;
        _shown = true;
        try
        {
            Show();
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    internal void Close()
    {
        if (!_shown)
        {
            return;
        }

        // Not shown from here, so a page that closes its menu as it hides is not hidden again.
        _shown = false;
        try
        {
            Hide();
        }
        catch (Exception exception)
        {
            NoesisHost.Report("A menu's page threw as it was hidden", exception);
        }

        _menu = null;
    }

    internal void KeepUp()
    {
        if (!_shown)
        {
            return;
        }

        try
        {
            Refresh();
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    internal void ReadActions(ActionManager actions)
    {
        if (!_shown)
        {
            return;
        }

        try
        {
            Read(actions);
        }
        catch (Exception exception)
        {
            Fail(exception);
        }
    }

    internal bool TakeBack()
    {
        if (!_shown)
        {
            return false;
        }

        try
        {
            return HandleBack();
        }
        catch (Exception exception)
        {
            Fail(exception);
            return true;
        }
    }

    private void Fail(Exception exception)
    {
        NoesisHost.Report("A menu's page threw, so it is closed until it is shown again", exception);
        Close();
    }
}
