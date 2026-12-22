using System;
using System.Collections.Generic;
using System.ComponentModel;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Interface.UI.Controls;
using Straylight.Framework.Interface.UI.Views;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// A tree of up to three levels shown as one view: pages, their sections, a section's parts, each level as tabs with one chosen, down
/// to the content shown. Open on the <see cref="MenuStack"/>, it holds its input context, may hold the game paused, and as the top
/// menu reads the menu actions: the pages turn round, the section keys open a page's sections, and Back answers a question no,
/// then lets the content shown take it, then closes the menu. Its view binds to it through the kit's view model.
/// </summary>
public sealed class Menu : INotifyPropertyChanged
{
    /// <summary>Pages, sections and parts.</summary>
    public const int MaxLevels = 3;

    private static readonly PropertyChangedEventArgs OpenChanged = new PropertyChangedEventArgs(nameof(IsOpen));
    private static readonly PropertyChangedEventArgs PageChanged = new PropertyChangedEventArgs(nameof(Page));
    private static readonly PropertyChangedEventArgs CurrentChanged = new PropertyChangedEventArgs(nameof(Current));
    private static readonly PropertyChangedEventArgs QuestionChanged = new PropertyChangedEventArgs(nameof(Question));

    public readonly View View;
    public readonly MenuNode Root;

    /// <summary>The context held while it is open, so only its actions are read; none holds none.</summary>
    public Tag InputContext;

    /// <summary>The reason the game is held paused while it is open; none lets the game run on under it.</summary>
    public Tag PauseReason;

    /// <summary>False keeps Back and <see cref="Close"/> from closing it, as the title's menu; the stack still can.</summary>
    public bool CanClose = true;

    public UICommand BackCommand { get; }
    public UICommand CloseCommand { get; }
    public UICommand NextPageCommand { get; }
    public UICommand PreviousPageCommand { get; }

    private MenuStack? _stack;
    private TextManager? _texts;
    private Question? _question;
    private MenuNode? _page;
    private MenuNode _current;
    private bool _open;
    private bool _focusPending;

    public Menu(View view, MenuNode root)
    {
        if (root.CountLevels() > MaxLevels)
        {
            throw new ArgumentException("A menu has at most three levels: pages, sections and parts.", nameof(root));
        }

        if (root.Owner is not null || root.Parent is not null)
        {
            throw new ArgumentException("The root is another menu's, or a node of one.", nameof(root));
        }

        View = view;
        Root = root;
        root.Owner = this;
        _page = root.Selected;
        _current = root.Leaf;
        BackCommand = new UICommand(Back);
        CloseCommand = new UICommand(Close);
        NextPageCommand = new UICommand(NextPage);
        PreviousPageCommand = new UICommand(PreviousPage);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public bool IsOpen
    {
        get
        {
            return _open;
        }
    }

    public IReadOnlyList<MenuNode> Pages
    {
        get
        {
            return Root.Children;
        }
    }

    /// <summary>The page chosen; null for a menu with no pages.</summary>
    public MenuNode? Page
    {
        get
        {
            return _page;
        }
    }

    /// <summary>The node shown deepest: the part, section or page whose content shows.</summary>
    public MenuNode Current
    {
        get
        {
            return _current;
        }
    }

    /// <summary>The question asked over the menu and waiting for an answer; null most of the time.</summary>
    public Question? Question
    {
        get
        {
            return _question;
        }
    }

    /// <summary>Chooses the way down to a node of this menu: its page, its section and itself.</summary>
    public void Go(MenuNode node)
    {
        MenuNode at = node;
        while (at.Parent is not null)
        {
            at = at.Parent;
        }

        if (at != Root)
        {
            throw new ArgumentException("The node is not in this menu.", nameof(node));
        }

        ChooseDown(node);
    }

    public void NextPage()
    {
        Root.Step(1);
    }

    public void PreviousPage()
    {
        Root.Step(-1);
    }

    /// <summary>Opens a section of the page shown by its place.</summary>
    public void ChooseSection(int index)
    {
        if (_page is not null)
        {
            _page.Select(index);
        }
    }

    /// <summary>Answers the question no, else lets the content shown take it, else closes the menu if it can be.</summary>
    public void Back()
    {
        if (_question is not null)
        {
            _question.Decline();
            return;
        }

        MenuContent? content = FindContent();
        if (content is not null && content.TakeBack())
        {
            return;
        }

        Close();
    }

    /// <summary>Closes it if it can be closed.</summary>
    public void Close()
    {
        if (CanClose && _stack is not null)
        {
            _stack.Close(this);
        }
    }

    /// <summary>Asks a question over the menu, answering the one waiting no.</summary>
    public void Ask(Question question)
    {
        if (_question is not null)
        {
            _question.Decline();
        }

        if (question.IsAnswered)
        {
            return;
        }

        question.Menu = this;
        if (_texts is not null)
        {
            question.Localize(_texts);
        }

        _question = question;
        PropertyChanged?.Invoke(this, QuestionChanged);
    }

    internal void Answered(Question question)
    {
        if (_question != question)
        {
            return;
        }

        _question = null;
        PropertyChanged?.Invoke(this, QuestionChanged);
    }

    internal void Opened(MenuStack stack, TextManager texts)
    {
        _stack = stack;
        _texts = texts;
        Root.Localize(texts);
        _open = true;
        _focusPending = true;
        Root.Show(this);
        PropertyChanged?.Invoke(this, OpenChanged);
    }

    internal void Shut()
    {
        if (_question is not null)
        {
            _question.Decline();
        }

        Root.Hide();
        _open = false;
        _stack = null;
        PropertyChanged?.Invoke(this, OpenChanged);
    }

    internal void Localize()
    {
        if (_texts is null)
        {
            return;
        }

        Root.Localize(_texts);
        if (_question is not null)
        {
            _question.Localize(_texts);
        }
    }

    /// <summary>Reads the menu actions as the top menu: Back, the pages, the sections and what the content shown takes.</summary>
    internal void Read(ActionManager actions, MenuActions keys)
    {
        if (!keys.Back.IsNone && actions.WasPressed(keys.Back))
        {
            Back();
            return;
        }

        if (_question is not null)
        {
            return;
        }

        if (!keys.NextPage.IsNone && actions.WasPressed(keys.NextPage))
        {
            NextPage();
        }
        else if (!keys.PreviousPage.IsNone && actions.WasPressed(keys.PreviousPage))
        {
            PreviousPage();
        }

        Tag[] sections = keys.Sections;
        for (int i = 0; i < sections.Length; i++)
        {
            if (!sections[i].IsNone && actions.WasPressed(sections[i]))
            {
                ChooseSection(i);
            }
        }

        MenuContent? content = FindContent();
        if (content is not null)
        {
            content.ReadActions(actions);
        }
    }

    /// <summary>Counts the question's time down and keeps the content shown up, as the top menu.</summary>
    internal void Update(float seconds)
    {
        if (_question is not null)
        {
            _question.Update(seconds);
        }

        MenuContent? content = FindContent();
        if (content is not null)
        {
            content.KeepUp();
        }
    }

    /// <summary>Once laid out after opening, hands the focus to its first control, a preferred one first.</summary>
    internal void FocusFirst()
    {
        if (!_focusPending)
        {
            return;
        }

        _focusPending = false;
        Focusing.First(View.Root);
    }

    internal void FocusAgain()
    {
        _focusPending = true;
    }

    internal void TellSelectionChanged()
    {
        MenuNode? page = Root.Selected;
        if (page != _page)
        {
            _page = page;
            PropertyChanged?.Invoke(this, PageChanged);
        }

        MenuNode current = Root.Leaf;
        if (current != _current)
        {
            _current = current;
            PropertyChanged?.Invoke(this, CurrentChanged);
        }
    }

    /// <summary>Chooses from the top down, so each level shows as it is chosen and none in between shows twice.</summary>
    private static void ChooseDown(MenuNode node)
    {
        MenuNode? parent = node.Parent;
        if (parent is null)
        {
            return;
        }

        ChooseDown(parent);
        parent.Select(node);
    }

    /// <summary>The content of the node shown deepest that has one.</summary>
    private MenuContent? FindContent()
    {
        for (MenuNode? node = _current; node is not null; node = node.Parent)
        {
            if (node.Content is not null)
            {
                return node.Content;
            }
        }

        return null;
    }
}
