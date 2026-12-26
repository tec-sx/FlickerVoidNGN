using System.Collections.Generic;
using Straylight.Framework.Elements.Models;
using Straylight.Kits.Interface.Menus;

namespace Straylight.Samples.Courtyard.Interface.Hud;

/// <summary>
/// The courtyard's action bar while a conversation goes on (Hud/Conversation.slview): who speaks and the line, with the key
/// that goes on, or the options with their keys; the key that leaves at the right.
/// </summary>
public sealed partial class ConversationPanel : ViewModel
{
    private readonly List<ChoiceSlot> _choices = new List<ChoiceSlot>();
    private string _speaker = string.Empty;
    private string _line = string.Empty;
    private bool _hasLine;
    private bool _waits;
    private bool _hasChoices;

    public ConversationPanel(KeyHint continueHint, KeyHint leaveHint)
    {
        ContinueHint = continueHint;
        LeaveHint = leaveHint;
        for (int i = 0; i < 3; i++)
        {
            _choices.Add(new ChoiceSlot());
        }
    }

    public string Speaker
    {
        get
        {
            return _speaker;
        }
    }

    public string Line
    {
        get
        {
            return _line;
        }
    }

    public bool HasLine
    {
        get
        {
            return _hasLine;
        }
    }

    /// <summary>Whether the line waits for the player's key.</summary>
    public bool Waits
    {
        get
        {
            return _waits;
        }
    }

    public bool HasChoices
    {
        get
        {
            return _hasChoices;
        }
    }

    public List<ChoiceSlot> Choices
    {
        get
        {
            return _choices;
        }
    }

    public KeyHint ContinueHint { get; }

    public KeyHint LeaveHint { get; }

    internal void ShowLine(string speaker, string line, bool waits)
    {
        Set(ref _speaker, speaker);
        Set(ref _line, line);
        Set(ref _hasLine, true);
        Set(ref _waits, waits);
    }

    internal void HideLine()
    {
        Set(ref _hasLine, false);
        Set(ref _waits, false);
    }

    internal void SetHasChoices(bool hasChoices)
    {
        Set(ref _hasChoices, hasChoices);
    }
}
