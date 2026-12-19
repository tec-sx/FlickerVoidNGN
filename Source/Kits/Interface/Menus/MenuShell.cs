using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Framework.Interface.UI;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Kits.Interface.Menus;

/// <summary>
/// What a menu's view binds to (Menus/MenuView.xaml): the Framework's <see cref="Menu"/> it shows, the word at the bar's left, the
/// way to the content shown, the key hints of the bottom bar and the words of a question's answers.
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
    private string _path = string.Empty;

    public MenuShell(string barLabel, AnswerTexts texts)
    {
        BarLabel = barLabel;
        _takesKeys = false;
        Texts = texts;
    }

    public Menu Menu
    {
        get
        {
            return _menu!;
        }
    }

    public string BarLabel { get; }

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

    public AnswerTexts Texts { get; }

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
            return _path;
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
    public static MenuShell Create(UIManager ui, MenuNode root, string barLabel, AnswerTexts texts)
    {
        MenuShell shell = new MenuShell(barLabel, texts);
        View view = ui.Views.Load("Menus/MenuView.xaml", shell);
        Menu menu = new Menu(view, root);
        shell._menu = menu;
        menu.PropertyChanged += shell.OnMenuChanged;
        shell.UpdatePath();
        return shell;
    }

    /// <summary>Adds a key hint to the bottom bar.</summary>
    public void AddHint(string key, string label)
    {
        KeyHint hint = new KeyHint();
        hint.Show(key, label);
        _hints.Add(hint);
    }

    /// <summary>Adds a key hint of several keys to the bottom bar, such as 1 2 3 for the sections.</summary>
    public void AddHint(string[] keys, string label)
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
            UpdatePath();
        }
    }

    private void UpdatePath()
    {
        Menu menu = _menu!;
        string path = string.Empty;
        MenuNode? page = menu.Page;
        if (page is not null)
        {
            MenuNode? level = menu.Current;
            while (level is not null && !ReferenceEquals(level, page))
            {
                path = " / " + level.Text + path;
                level = level.Parent;
            }

            path = page.Text + path;
        }

        Set(ref _path, path, PathChanged);
    }
}
