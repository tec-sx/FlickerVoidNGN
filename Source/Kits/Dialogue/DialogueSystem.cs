using Straylight.Framework;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Rules;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The dialogue kit's turn, early in the logic: clears last frame's events, ends a conversation whose graph or owner is gone, holds
/// the dialogue's input context while one goes on, and answers its keys: <c>Input.Accept</c> goes on from a line,
/// <c>Input.Choice.1</c> to <c>3</c> take an option, <c>Input.Back</c> leaves.
/// </summary>
public sealed class DialogueSystem : GameSystem
{
    public const int Order = -50;

    private readonly Conversations _conversations;
    private readonly ActionManager? _input;
    private readonly Tag _context;
    private readonly Tag _accept;
    private readonly Tag _back;
    private readonly Tag[] _choose = new Tag[ChoiceNode.MaxOptions];
    private bool _holdsContext;

    public DialogueSystem(Conversations conversations, ActionManager? input, TagRegistry tags)
        : base("dialogue kit")
    {
        _conversations = conversations;
        _input = input;
        _context = tags.Get(DialogueKit.DialogueContext);
        _accept = tags.Get(DialogueKit.AcceptAction);
        _back = tags.Get(DialogueKit.BackAction);
        for (int i = 0; i < _choose.Length; i++)
        {
            _choose[i] = tags.Get(DialogueKit.ChooseActions[i]);
        }
    }

    public override void Update(in FrameTime time)
    {
        _conversations.Events.Clear();
        _conversations.Update();
        if (_input is null)
        {
            return;
        }

        if (_conversations.IsActive && !_holdsContext)
        {
            _input.PushContext(_context);
            _holdsContext = true;
            return;
        }

        if (!_conversations.IsActive)
        {
            if (_holdsContext)
            {
                _input.PopContext(_context);
                _holdsContext = false;
            }

            return;
        }

        if (_input.WasPressed(_back))
        {
            _conversations.End();
            return;
        }

        if (_conversations.HasLine && _input.WasPressed(_accept))
        {
            _conversations.Advance();
            return;
        }

        for (int i = 0; i < _choose.Length; i++)
        {
            if (_input.WasPressed(_choose[i]))
            {
                _conversations.Choose(i);
                return;
            }
        }
    }
}
