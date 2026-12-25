using System;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Flow;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Dialogue;

/// <summary>
/// The one conversation at a time: it starts a participant's flow graph with whoever talks to it, holds the line spoken and the
/// choices offered for the interface to show, and takes the player's answers (<see cref="Advance"/>, <see cref="Choose"/>,
/// <see cref="End"/>). It ends as its graph finishes, as it is ended, or as its owner is gone. A line from another flow (a scene
/// played by a trigger) shows the same way, with no owner. It makes nothing each frame.
/// </summary>
public sealed class Conversations
{
    private readonly Game _game;
    private readonly DialogueKind _kind;
    private readonly EventList<DialogueEvent> _events;
    private readonly ChoiceView[] _choices = new ChoiceView[ChoiceNode.MaxOptions];
    private FlowRun? _run;
    private Entity _instigator;
    private Entity _owner;
    private bool _active;
    private FlowRun? _lineRun;
    private LineNode? _lineNode;
    private SpeakerDefinition? _speaker;
    private LocalizedText _text;
    private bool _lineDone;
    private FlowRun? _choiceRun;
    private ChoiceNode? _choiceNode;
    private int _choiceCount;
    private int _chosen = -1;

    public Conversations(Game game, DialogueKind kind, EventList<DialogueEvent> events)
    {
        _game = game;
        _kind = kind;
        _events = events;
    }

    public DialogueKind Kind
    {
        get
        {
            return _kind;
        }
    }

    public EventList<DialogueEvent> Events
    {
        get
        {
            return _events;
        }
    }

    public bool IsActive
    {
        get
        {
            return _active;
        }
    }

    /// <summary>Who started the conversation, usually the player.</summary>
    public Entity Instigator
    {
        get
        {
            return _instigator;
        }
    }

    /// <summary>Whose conversation it is, usually the one talked to.</summary>
    public Entity Owner
    {
        get
        {
            return _owner;
        }
    }

    public bool HasLine
    {
        get
        {
            return _lineNode is not null;
        }
    }

    /// <summary>Who says the line: the line's speaker, else the owner's; null when neither has one.</summary>
    public SpeakerDefinition? Speaker
    {
        get
        {
            return _speaker;
        }
    }

    public LocalizedText Text
    {
        get
        {
            return _text;
        }
    }

    /// <summary>Whether the line waits for the player to go on.</summary>
    public bool LineWaits
    {
        get
        {
            return _lineNode is not null && _lineNode.Seconds <= 0;
        }
    }

    /// <summary>The options offered now, in order; empty while no choice waits.</summary>
    public ReadOnlySpan<ChoiceView> Choices
    {
        get
        {
            return new ReadOnlySpan<ChoiceView>(_choices, 0, _choiceCount);
        }
    }

    /// <summary>Starts the owner's conversation with the instigator; false while another runs, when the owner has none or when its file can't be read, which is told.</summary>
    public bool Start(Entity instigator, Entity owner)
    {
        int at;
        if (_active || !_kind.Table.TryGetRow(owner, out at))
        {
            return false;
        }

        string path = _kind.Table.Rows[at].Conversation;
        if (path.Length == 0)
        {
            return false;
        }

        FlowGraph? graph;
        string problem;
        if (!_game.Flow.TryLoad(path, out graph, out problem))
        {
            string name = _game.Names.GetName(owner);
            LogCategory log = _game.Engine.Log.Category("Dialogue");
            log.Write(LogLevel.Error, name + " has nothing to say: " + problem);
            return false;
        }

        _active = true;
        _instigator = instigator;
        _owner = owner;
        _game.RuleChanges.Move();
        Tell(DialogueEventType.Started);
        RuleContext context = _game.Flow.CreateContext(instigator, owner);
        _run = _game.Flow.Start(graph, in context);
        if (_run.IsFinished)
        {
            End();
        }

        return true;
    }

    /// <summary>Goes on from the line shown, when it waits for the player.</summary>
    public void Advance()
    {
        if (_lineNode is not null)
        {
            _lineDone = true;
        }
    }

    /// <summary>Takes the option at this place among those offered; false when there is none or it is locked.</summary>
    public bool Choose(int index)
    {
        if (_choiceNode is null || index < 0 || index >= _choiceCount || !_choices[index].IsAvailable)
        {
            return false;
        }

        _chosen = _choices[index].Option;
        _choiceCount = 0;
        return true;
    }

    /// <summary>Ends the conversation and stops its graph.</summary>
    public void End()
    {
        if (!_active)
        {
            return;
        }

        FlowRun? run = _run;
        _run = null;
        _active = false;
        _game.RuleChanges.Move();
        if (run is not null && !run.IsFinished)
        {
            _game.Flow.Stop(run);
        }

        ClearLine();
        ClearChoices();
        Tell(DialogueEventType.Ended);
        _instigator = Entity.None;
        _owner = Entity.None;
    }

    /// <summary>Once a frame: ends the conversation whose graph finished or whose owner or instigator is gone.</summary>
    public void Update()
    {
        if (!_active)
        {
            return;
        }

        bool finished = _run is null || _run.IsFinished;
        bool left = !_instigator.IsNone && !_game.Entities.IsAlive(_instigator);
        if (finished || left || !_game.Entities.IsAlive(_owner))
        {
            End();
        }
    }

    internal void ShowLine(FlowRun run, LineNode node)
    {
        ClearChoices();
        _lineRun = run;
        _lineNode = node;
        _lineDone = false;
        _text = node.Text;
        _speaker = node.Speaker.Value;
        if (_speaker is null)
        {
            _speaker = FindSpeaker(run.Context.Target);
        }

        Tell(DialogueEventType.Line);
    }

    /// <summary>Whether the player went on from this line; the line is taken down as it says so.</summary>
    internal bool TakeLineDone(FlowRun run, LineNode node)
    {
        if (_lineNode != node || _lineRun != run || !_lineDone)
        {
            return false;
        }

        ClearLine();
        return true;
    }

    internal void ShowChoices(FlowRun run, ChoiceNode node)
    {
        ClearLine();
        _choiceRun = run;
        _choiceNode = node;
        _chosen = -1;
        _choiceCount = 0;
        bool any = false;
        int count = Math.Min(node.Options.Length, ChoiceNode.MaxOptions);
        RuleContext context = run.Context;
        for (int i = 0; i < count; i++)
        {
            ChoiceOption option = node.Options[i];
            LocalizedText needs;
            bool available = option.CanTry(in context, _game.Rules.Checks, out needs);
            if (!available && option.HideLocked)
            {
                continue;
            }

            any = any || available;
            ref ChoiceView view = ref _choices[_choiceCount];
            view.Text = option.Text;
            view.IsAvailable = available;
            view.Reason = needs;
            view.Check = option.Check;
            view.Option = i;
            _choiceCount++;
        }

        if (!any)
        {
            ClearChoices();
            End();
            return;
        }

        Tell(DialogueEventType.Choices);
    }

    /// <summary>Tries the option taken and applies what follows; false when its check was failed.</summary>
    internal bool Take(FlowRun run, ChoiceOption option)
    {
        RuleContext context = run.Context;
        if (option.Check.IsNone || option.Try(in context, _game.Rules.Checks) == RequirementOutcomeType.Passed)
        {
            option.Effects.Apply(in context);
            return true;
        }

        option.FailedEffects.Apply(in context);
        return false;
    }

    /// <summary>The option the player took at this node, or -1; the choices are taken down as it says so.</summary>
    internal int TakeChosen(FlowRun run, ChoiceNode node)
    {
        if (_choiceNode != node || _choiceRun != run || _chosen < 0)
        {
            return -1;
        }

        int chosen = _chosen;
        ClearChoices();
        return chosen;
    }

    private SpeakerDefinition? FindSpeaker(Entity entity)
    {
        int at;
        if (_kind.Table.TryGetRow(entity, out at))
        {
            return _kind.Table.Rows[at].Speaker;
        }

        return null;
    }

    private void ClearLine()
    {
        _lineRun = null;
        _lineNode = null;
        _lineDone = false;
        _speaker = null;
        _text = LocalizedText.Empty;
    }

    private void ClearChoices()
    {
        _choiceRun = null;
        _choiceNode = null;
        _choiceCount = 0;
        _chosen = -1;
    }

    private void Tell(DialogueEventType type)
    {
        DialogueEvent change = new DialogueEvent();
        change.Type = type;
        change.Owner = _owner;
        _events.Add(in change);
    }
}
