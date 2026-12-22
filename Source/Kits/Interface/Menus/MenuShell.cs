using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Menus;

/// <summary>
/// What a menu's view binds to (Menus/MenuView.xaml): the Framework's <see cref="Menu"/> it shows, the word at the bar's left, the
/// way to the content shown and the key hints of the bottom bar.
/// </summary>
public sealed class MenuShell : Model
{
    private static readonly PropertyChangedEventArgs OpenChanged = new PropertyChangedEventArgs(nameof(IsOpen));
    private static readonly PropertyChangedEventArgs QuestionChanged = new PropertyChangedEventArgs(nameof(Question));
    private static readonly PropertyChangedEventArgs PathChanged = new PropertyChangedEventArgs(nameof(Path));
    private static readonly PropertyChangedEventArgs SplashChanged = new PropertyChangedEventArgs(nameof(ShowsSplash));

    private bool _showsSplash;

    private readonly List<KeyHint> _hints = new List<KeyHint>();
    private Menu? _menu;
    private readonly bool _takesKeys;

    public MenuShell(LocalizedText barLabel)
    {
        BarLabel = barLabel;
        _takesKeys = false;
    }

    public Menu Menu
    {
        get
        {
            return _menu!;
        }
    }

    public LocalizedText BarLabel { get; }

    /// <summary>
    /// Whether the menu shows the game's title picture behind it, under a shade where the menu is, as the title's does: the
    /// <c>TitleSplash</c> template the game adds, if any, over the dark void.
    /// </summary>
    public bool ShowsSplash
    {
        get
        {
            return _showsSplash;
        }
        set
        {
            if (_showsSplash != value)
            {
                _showsSplash = value;
                Notify(SplashChanged);
            }
        }
    }

    public bool IsOpen
    {
        get
        {
            return _menu is not null && _menu.IsOpen;
        }
    }

    public IReadOnlyList<MenuNode> Pages
    {
        get
        {
            return _menu!.Pages;
        }
    }

    public MenuNode Root
    {
        get
        {
            return _menu!.Root;
        }
    }

    public UICommand CloseCommand
    {
        get
        {
            return _menu!.CloseCommand;
        }
    }

    public bool CanClose
    {
        get
        {
            return _menu is not null && _menu.CanClose;
        }
    }

    public Question? Question
    {
        get
        {
            if (_menu is null)
            {
                return null;
            }

            return _menu.Question;
        }
    }

    /// <summary>The page and each level under it down to the one shown (JOURNAL / LETTERS / SENT), as the bottom bar tells where the player is.</summary>
    public string Path
    {
        get
        {
            Menu menu = _menu!;
            MenuNode? page = menu.Page;
            if (page is null)
            {
                return string.Empty;
            }

            string path = string.Empty;
            MenuNode? level = menu.Current;
            while (level is not null && !ReferenceEquals(level, page))
            {
                path = " / " + level.Text + path;
                level = level.Parent;
            }

            return page.Text + path;
        }
    }

    public List<KeyHint> Hints
    {
        get
        {
            return _hints;
        }
    }

    /// <summary>True while the content shown takes every key; the kit's contents never do.</summary>
    public bool TakesKeys
    {
        get
        {
            return _takesKeys;
        }
    }

    /// <summary>Makes the view and the menu over it; the shell is the view's data.</summary>
    public static MenuShell Create(UIManager ui, MenuNode root, LocalizedText barLabel)
    {
        MenuShell shell = new MenuShell(barLabel);
        View view = ui.Views.Load("Menus/MenuView.xaml", shell);
        Menu menu = new Menu(view, root);
        shell._menu = menu;
        menu.PropertyChanged += shell.OnMenuChanged;
        return shell;
    }

    /// <summary>Adds a key hint to the bottom bar.</summary>
    public void AddHint(string key, LocalizedText label)
    {
        KeyHint hint = new KeyHint();
        hint.Show(key, label);
        _hints.Add(hint);
    }

    /// <summary>Adds a key hint of several keys to the bottom bar, such as 1 2 3 for the sections.</summary>
    public void AddHint(string[] keys, LocalizedText label)
    {
        KeyHint hint = new KeyHint();
        hint.Show(keys, label);
        _hints.Add(hint);
    }

    private void OnMenuChanged(object? sender, PropertyChangedEventArgs changed)
    {
        string? name = changed.PropertyName;
        if (name == nameof(Menu.IsOpen))
        {
            Notify(OpenChanged);
        }
        else if (name == nameof(Menu.Question))
        {
            Notify(QuestionChanged);
        }
        else
        {
            Notify(PathChanged);
        }
    }
}
