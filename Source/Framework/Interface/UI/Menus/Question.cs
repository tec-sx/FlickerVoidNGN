using System;
using System.ComponentModel;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Interface.UI.Menus;

/// <summary>
/// A yes or no a menu asks over itself before a step that loses something (leaving a game, writing over a save) or that may need
/// taking back (a new window size): yes takes the step, no stays as things were. With a time it answers no by itself when the time
/// runs out. It is answered once.
/// </summary>
public sealed class Question : INotifyPropertyChanged
{
    private static readonly PropertyChangedEventArgs SaidChanged = new PropertyChangedEventArgs(nameof(Said));
    private static readonly PropertyChangedEventArgs LineChanged = new PropertyChangedEventArgs(nameof(Line));
    private static readonly PropertyChangedEventArgs SecondsChanged = new PropertyChangedEventArgs(nameof(SecondsLeft));
    private static readonly PropertyChangedEventArgs AnsweredChanged = new PropertyChangedEventArgs(nameof(IsAnswered));

    public readonly LocalizedText Text;

    /// <summary>A line under the question, such as what is lost; empty for none.</summary>
    public readonly LocalizedText Detail;

    /// <summary>Seconds before it answers no by itself; 0: never.</summary>
    public readonly float AnswersItselfAfter;

    public UICommand AcceptCommand { get; }
    public UICommand DeclineCommand { get; }

    private readonly Action _yes;
    private readonly Action? _no;
    private float _left;
    private int _secondsLeft;
    private bool _answered;
    private string _said;
    private string _line;
    private Menu? _menu;

    public Question(LocalizedText text, LocalizedText detail, Action yes, Action? no, float answersItselfAfter)
    {
        Text = text;
        Detail = detail;
        AnswersItselfAfter = answersItselfAfter;
        _yes = yes;
        _no = no;
        _left = answersItselfAfter;
        _secondsLeft = (int)MathF.Ceiling(answersItselfAfter);
        _said = text.Text ?? string.Empty;
        _line = detail.Text ?? string.Empty;
        AcceptCommand = new UICommand(Accept);
        DeclineCommand = new UICommand(Decline);
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The question in the chosen language.</summary>
    public string Said
    {
        get
        {
            return _said;
        }
    }

    public string Line
    {
        get
        {
            return _line;
        }
    }

    /// <summary>The whole seconds left before it answers itself, as a countdown shows them; 0 with no time.</summary>
    public int SecondsLeft
    {
        get
        {
            return _secondsLeft;
        }
    }

    public bool IsAnswered
    {
        get
        {
            return _answered;
        }
    }

    /// <summary>Answers yes: the step is taken.</summary>
    public void Accept()
    {
        Answer(_yes);
    }

    /// <summary>Answers no: things stay as they were.</summary>
    public void Decline()
    {
        Answer(_no);
    }

    internal Menu? Menu
    {
        get
        {
            return _menu;
        }
        set
        {
            _menu = value;
        }
    }

    /// <summary>Counts its time down by real seconds, answering no when it runs out.</summary>
    internal void Update(float seconds)
    {
        if (AnswersItselfAfter <= 0 || _answered)
        {
            return;
        }

        _left -= seconds;
        if (_left <= 0)
        {
            Decline();
            return;
        }

        int whole = (int)MathF.Ceiling(_left);
        if (whole != _secondsLeft)
        {
            _secondsLeft = whole;
            PropertyChanged?.Invoke(this, SecondsChanged);
        }
    }

    internal void Localize(TextManager texts)
    {
        string said = string.Empty;
        if (!Text.IsEmpty)
        {
            said = texts.Get(in Text);
        }

        string line = string.Empty;
        if (!Detail.IsEmpty)
        {
            line = texts.Get(in Detail);
        }

        if (!string.Equals(said, _said, StringComparison.Ordinal))
        {
            _said = said;
            PropertyChanged?.Invoke(this, SaidChanged);
        }

        if (!string.Equals(line, _line, StringComparison.Ordinal))
        {
            _line = line;
            PropertyChanged?.Invoke(this, LineChanged);
        }
    }

    private void Answer(Action? answer)
    {
        if (_answered)
        {
            return;
        }

        _answered = true;
        AcceptCommand.IsEnabled = false;
        DeclineCommand.IsEnabled = false;
        PropertyChanged?.Invoke(this, AnsweredChanged);
        if (answer is not null)
        {
            try
            {
                answer();
            }
            catch (Exception exception)
            {
                NoesisHost.Report("The answer to a menu's question threw", exception);
            }
        }

        Menu? menu = _menu;
        _menu = null;
        if (menu is not null)
        {
            menu.Answered(this);
        }
    }
}
