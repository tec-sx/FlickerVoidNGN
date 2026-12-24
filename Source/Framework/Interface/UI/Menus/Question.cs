using System;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Framework.UI.Menus;

/// <summary>
/// A yes or no a menu asks over itself before a step that loses something (leaving a game, writing over a save) or that may need
/// taking back (a new window size): yes takes the step, no stays as things were. With a time it answers no by itself when the time
/// runs out. It is answered once.
/// </summary>
public sealed partial class Question : ViewModel
{
    public readonly LocalizedText Text;

    /// <summary>A line under the question, such as what is lost; empty for none.</summary>
    public readonly LocalizedText Detail;

    /// <summary>Seconds before it answers no by itself; 0: never.</summary>
    public readonly float AnswersItselfAfter;

    private readonly Action _yes;
    private readonly Action? _no;
    private float _left;
    private int _secondsLeft;
    private bool _answered;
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
        Set(ref _secondsLeft, whole);
    }

    private void Answer(Action? answer)
    {
        if (_answered)
        {
            return;
        }

        _answered = true;
        Changed();
        Menu? menu = _menu;
        _menu = null;
        if (answer is not null)
        {
            Run(answer, menu);
        }

        if (menu is not null)
        {
            menu.Answered(this);
        }
    }

    // What an answer throws is told, and its question goes all the same.
    private static void Run(Action answer, Menu? menu)
    {
        try
        {
            answer();
        }
        catch (Exception exception)
        {
            if (menu is null)
            {
                throw;
            }

            menu.Tell("The answer to a menu's question threw", exception);
        }
    }
}
