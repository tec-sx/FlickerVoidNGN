using System.Collections.ObjectModel;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Flows;
using Straylight.Editor.Core.Inspector;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Setups;

/// <summary>
/// The setup editor's States view (board 10): one machine of the setup on the canvas, its states with the variations the motion
/// maps give their motions, its groups round their states and its transitions as labelled arrows; the selected state's values,
/// the transitions leaving it and the selected transition's rules, each edit made in the setup at once and reported to
/// <paramref name="edited"/>.
/// </summary>
public sealed partial class SetupStatesViewModel : ObservableObject, ICanvasGraph
{
    /// <summary>The room a group leaves round its states, and above them for its name.</summary>
    public const double GroupMargin = 40;

    public const double GroupHeader = 28;

    /// <summary>How far apart the two arrows of a pair of states that go both ways are drawn.</summary>
    public const double PairGap = 18;

    private readonly PoseGraphFile _setup;
    private readonly Action _edited;
    private readonly Func<MotionStack> _motions;
    private readonly SetupTypes _types;

    /// <summary>The kinds of file a state plays straight.</summary>
    private static readonly string[] s_playable = [".slclip", ".slblend"];

    /// <param name="setup">The setup file, edited in place.</param>
    /// <param name="edited">Told after each edit.</param>
    /// <param name="motions">The motion maps the variations are read from.</param>
    /// <param name="files">The content's files of the given extensions, which the Plays picker lists.</param>
    public SetupStatesViewModel(
        PoseGraphFile setup,
        Action edited,
        Func<MotionStack>? motions = null,
        Func<IReadOnlyList<string>, IReadOnlyList<string>>? files = null,
        SetupTypes? types = null)
    {
        _setup = setup;
        _edited = edited;
        _types = types ?? new SetupTypes();
        _motions = motions ?? (static () => MotionStack.Empty);
        Func<IReadOnlyList<string>, IReadOnlyList<string>> find = files ?? (static _ => []);
        PlaysPicker = new AssetPickerViewModel(() => find(s_playable), true, ChoosePlays);
        Machines = [.. setup.Machines.Keys];
        Machine = Machines.FirstOrDefault() ?? "";
    }

    public event Action? BoxesChanged;

    public IReadOnlyList<string> Machines { get; private set; }

    /// <summary>The machine shown.</summary>
    [ObservableProperty]
    public partial string Machine { get; set; }

    public FlowCanvasView View { get; } = new();

    public ObservableCollection<SetupStateNode> States { get; } = [];

    public ObservableCollection<SetupGroupBox> Groups { get; } = [];

    public ObservableCollection<SetupArrow> Arrows { get; } = [];

    public ObservableCollection<SetupCommentNode> Comments { get; } = [];

    public IEnumerable<CanvasBox> Boxes => States.Select(static state => new CanvasBox(state.X, state.Y, SetupStateNode.Width, state.Height, state.IsSelected));

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasState), nameof(StateName), nameof(StateMotion), nameof(StatePlays), nameof(StateBlendIn), nameof(StateWhenBusy))]
    [NotifyPropertyChangedFor(nameof(StatePlace), nameof(StateVariations))]
    public partial SetupStateNode? SelectedState { get; private set; }

    public bool HasState => SelectedState is not null;

    /// <summary>The transitions leaving the selected state and the groups it is in.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<SetupTransitionRow> Transitions { get; private set; } = [];

    /// <summary>Which of them leave a group rather than the state (<c>Use and Talk from Ground</c>), or empty.</summary>
    [ObservableProperty]
    public partial string GroupNote { get; private set; } = "";

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTransition), nameof(TransitionTitle), nameof(TransitionHeldFor), nameof(TransitionBlend), nameof(TransitionCurve), nameof(TransitionSync), nameof(TransitionPriority))]
    public partial SetupTransitionRow? SelectedTransition { get; private set; }

    public bool HasTransition => SelectedTransition is not null;

    public string TransitionTitle => SelectedTransition is { } row ? $"To {row.To}" : "";

    [ObservableProperty]
    public partial IReadOnlyList<SetupConditionRow> Conditions { get; private set; } = [];

    /// <summary>The machine shown's name; a new name renames it, unless another machine has it.</summary>
    public string MachineName
    {
        get => Machine;
        set => RenameMachine(value);
    }

    /// <summary>The scope the machine shown plays into; empty is the scope of its own name.</summary>
    public string MachineScope
    {
        get => Current?.Scope ?? "";
        set
        {
            if (Current is { } machine && machine.Scope != value)
            {
                machine.Scope = value;
                Edited();
                OnPropertyChanged();
            }
        }
    }

    /// <summary>The setup's scopes, which a machine plays into.</summary>
    public IReadOnlyList<string> Scopes => _setup.Scopes;

    /// <summary>Adds a machine named <c>Machine</c>, or the first free name after it, and shows it.</summary>
    public void AddMachine()
    {
        string name = "Machine";
        int number = 2;
        while (_setup.Machines.ContainsKey(name))
        {
            name = $"Machine {number}";
            number++;
        }

        _setup.Machines[name] = new SetupMachine();
        Machines = [.. _setup.Machines.Keys];
        OnPropertyChanged(nameof(Machines));
        Machine = name;
        _edited();
    }

    /// <summary>Removes the machine shown and shows the first left.</summary>
    public void RemoveMachine()
    {
        if (!_setup.Machines.Remove(Machine))
        {
            return;
        }

        Machines = [.. _setup.Machines.Keys];
        OnPropertyChanged(nameof(Machines));
        Machine = Machines.FirstOrDefault() ?? "";
        _edited();
    }

    /// <summary>The setup's parameters, which parameter conditions compare.</summary>
    public IReadOnlyList<string> Parameters => [.. _setup.Parameters.Keys];

    /// <summary>The file the selected state plays straight, picked from the content's clips and blend spaces.</summary>
    public AssetPickerViewModel PlaysPicker { get; }

    /// <summary>Where the selected state is: its machine's scope and the groups it is in.</summary>
    public string StatePlace
    {
        get
        {
            if (SelectedState is not { } state || Current is not { } machine)
            {
                return "";
            }

            List<string> parts = [state.Scope];
            foreach ((string group, List<string> members) in machine.Groups)
            {
                if (members.Contains(state.Name))
                {
                    parts.Add(group);
                }
            }

            return string.Join(" · ", parts);
        }
    }

    /// <summary>The variations of the selected state's motion that the motion maps give, in their order.</summary>
    public IReadOnlyList<SetupStateRow> StateVariations => SelectedState is { } state ? [.. state.Rows.Where(static row => row.IsVariation)] : [];

    /// <summary>The motions a state may play: those the motion maps do and the states' own names, in order.</summary>
    public IReadOnlyList<string> MotionChoices
    {
        get
        {
            SortedSet<string> names = new(StringComparer.Ordinal);
            foreach (MotionMapFile map in _motions().Maps)
            {
                names.UnionWith(map.Motions.Keys);
            }

            if (Current is { } machine)
            {
                names.UnionWith(machine.States.Keys);
            }

            return [.. names];
        }
    }

    public string StateName
    {
        get => SelectedState?.Name ?? "";
        set => Rename(value);
    }

    /// <summary>The motion the state plays through the motion maps; empty is the state's name.</summary>
    public string StateMotion
    {
        get => SelectedState?.State.Motion ?? "";
        set => ChangeState(state => state.Motion != value, state => state.Motion = value);
    }

    /// <summary>A file the state plays straight, past the motion maps.</summary>
    public string StatePlays
    {
        get => SelectedState?.State.Plays ?? "";
        set => ChangeState(state => state.Plays != value, state => state.Plays = value);
    }

    public float StateBlendIn
    {
        get => SelectedState?.State.BlendIn ?? 0;
        set => ChangeState(state => state.BlendIn != value, state => state.BlendIn = value);
    }

    public WhenBusy StateWhenBusy
    {
        get => SelectedState?.State.WhenBusy ?? WhenBusy.Interrupt;
        set => ChangeState(state => state.WhenBusy != value, state => state.WhenBusy = value);
    }

    public float TransitionHeldFor
    {
        get => SelectedTransition?.Transition.HeldFor ?? 0;
        set => ChangeTransition(transition => transition.HeldFor != value, transition => transition.HeldFor = value);
    }

    public float TransitionBlend
    {
        get => SelectedTransition?.Transition.Blend ?? 0;
        set => ChangeTransition(transition => transition.Blend != value, transition => transition.Blend = value);
    }

    public FadeCurve TransitionCurve
    {
        get => SelectedTransition?.Transition.Curve ?? FadeCurve.Ease;
        set => ChangeTransition(transition => transition.Curve != value, transition => transition.Curve = value);
    }

    public TransitionSync TransitionSync
    {
        get => SelectedTransition?.Transition.Sync ?? TransitionSync.None;
        set => ChangeTransition(transition => transition.Sync != value, transition => transition.Sync = value);
    }

    public int TransitionPriority
    {
        get => SelectedTransition?.Transition.Priority ?? 0;
        set => ChangeTransition(transition => transition.Priority != value, transition => transition.Priority = value);
    }

    private SetupMachine? Current => _setup.Machines.GetValueOrDefault(Machine);

    public SetupStateNode? Find(string name) => States.FirstOrDefault(state => state.Name == name);

    /// <summary>Selects the state, with the first transition leaving it, or nothing.</summary>
    public void Select(SetupStateNode? state)
    {
        SetSelectedState(state);
        ShowTransition(Transitions.FirstOrDefault());
    }

    /// <summary>Selects the arrow's transition, and the state it leaves (a group's first state when it leaves a group).</summary>
    public void Select(SetupArrow arrow)
    {
        SetupTransition transition = arrow.Transition;
        SetupStateNode? from = Find(transition.From);
        if (from is null && Current?.Groups.GetValueOrDefault(transition.From) is { Count: > 0 } members)
        {
            from = SelectedState is { } shown && members.Contains(shown.Name) ? shown : Find(members[0]);
        }

        SetSelectedState(from);
        SetupTransitionRow? row = Transitions.FirstOrDefault(candidate => ReferenceEquals(candidate.Transition, transition));
        row ??= CreateRow(transition);
        ShowTransition(row);
    }

    public void SelectTransition(SetupTransitionRow? row) => ShowTransition(row);

    /// <summary>Adds a state at the canvas point, named <c>State</c> or the first free name after it, and selects it.</summary>
    public void AddState(double x, double y)
    {
        if (Current is not { } machine)
        {
            return;
        }

        string name = FreeName(machine, "State");
        machine.States[name] = new SetupState { X = (float)x, Y = (float)y };
        if (machine.Entry.Length == 0 && machine.States.Count == 1)
        {
            machine.Entry = name;
        }

        Edited();
        Select(Find(name));
    }

    /// <summary>Removes the state, the transitions to and from it, and its place in groups.</summary>
    public void Remove(SetupStateNode state)
    {
        if (Current is not { } machine || !machine.States.Remove(state.Name))
        {
            return;
        }

        machine.Transitions.RemoveAll(transition => transition.From == state.Name || transition.To == state.Name);
        foreach (List<string> members in machine.Groups.Values)
        {
            members.Remove(state.Name);
        }

        if (machine.Entry == state.Name)
        {
            machine.Entry = machine.States.Keys.FirstOrDefault() ?? "";
        }

        Edited();
    }

    /// <summary>Removes the transition.</summary>
    public void Remove(SetupTransition transition)
    {
        if (Current is { } machine && machine.Transitions.Remove(transition))
        {
            Edited();
        }
    }

    /// <summary>Makes the state the one the machine starts in.</summary>
    public void SetEntry(SetupStateNode state)
    {
        if (Current is { } machine && machine.Entry != state.Name)
        {
            machine.Entry = state.Name;
            Edited();
        }
    }

    /// <summary>Adds a transition from one state to another, with no conditions yet, and selects it.</summary>
    public void Connect(SetupStateNode from, SetupStateNode to)
    {
        if (Current is not { } machine || from == to)
        {
            return;
        }

        SetupTransition transition = new() { From = from.Name, To = to.Name };
        machine.Transitions.Add(transition);
        Edited();
        SetupArrow arrow = Arrows.First(candidate => ReferenceEquals(candidate.Transition, transition));
        Select(arrow);
    }

    /// <summary>Moves the state to the canvas point, its group and arrows with it; one undo step per move, on <see cref="EndMove"/>.</summary>
    public void MoveState(SetupStateNode state, double x, double y)
    {
        state.MoveTo(x, y);
        Layout();
    }

    /// <summary>Reports a finished drag as one edit.</summary>
    public void EndMove() => _edited();

    /// <summary>Groups the states whose boxes lie wholly inside the canvas box, named <c>Group</c> or the first free name after it.</summary>
    public void Group(double left, double top, double right, double bottom)
    {
        if (Current is not { } machine)
        {
            return;
        }

        List<string> inside = [];
        foreach (SetupStateNode state in States)
        {
            if (state.X >= left && state.Y >= top && state.X + SetupStateNode.Width <= right && state.Y + state.Height <= bottom)
            {
                inside.Add(state.Name);
            }
        }

        if (inside.Count == 0)
        {
            return;
        }

        string name = FreeName(machine, "Group");
        machine.Groups[name] = inside;
        Edited();
    }

    /// <summary>Renames the group and the transitions to and from it; false when the name is empty or another state or group has it.</summary>
    public bool RenameGroup(string group, string value)
    {
        string name = value.Trim();
        if (Current is not { } machine || !machine.Groups.ContainsKey(group) || name.Length == 0)
        {
            return false;
        }

        if (name == group)
        {
            return true;
        }

        if (machine.States.ContainsKey(name) || machine.Groups.ContainsKey(name))
        {
            return false;
        }

        Dictionary<string, List<string>> renamed = [];
        foreach ((string key, List<string> members) in machine.Groups)
        {
            renamed[key == group ? name : key] = members;
        }

        machine.Groups = renamed;
        RenameEnds(machine, group, name);
        Edited();
        return true;
    }

    /// <summary>Removes the group, and the transitions to and from it, leaving its states.</summary>
    public void Ungroup(string group)
    {
        if (Current is not { } machine || !machine.Groups.Remove(group))
        {
            return;
        }

        machine.Transitions.RemoveAll(transition => transition.From == group || transition.To == group);
        Edited();
    }

    /// <summary>Adds an empty note at the canvas point.</summary>
    public void AddComment(double x, double y)
    {
        if (Current is not { } machine)
        {
            return;
        }

        SetupComment comment = new() { X = (float)x, Y = (float)y };
        machine.Comments.Add(comment);
        Comments.Add(new SetupCommentNode(comment, _edited));
        _edited();
    }

    /// <summary>Moves the note to the canvas point; one undo step per move, on <see cref="EndMove"/>.</summary>
    public void MoveComment(SetupCommentNode comment, double x, double y) => comment.MoveTo(x, y);

    public void Remove(SetupCommentNode comment)
    {
        if (Current is { } machine && machine.Comments.Remove(comment.Comment))
        {
            Comments.Remove(comment);
            _edited();
        }
    }

    public void AddCondition(SetupConditionKind kind)
    {
        if (SelectedTransition is not { } row)
        {
            return;
        }

        AnimationCondition condition = kind switch
        {
            SetupConditionKind.Tag => new AnimationTagCondition { Tag = _types.GetTag("Tag") },
            SetupConditionKind.Done => new StateDoneCondition(),
            _ => new ParameterCondition { Parameter = Parameters.FirstOrDefault() ?? "" },
        };

        row.Transition.Conditions.Add(condition);
        TransitionChanged();
    }

    public void RemoveCondition(SetupConditionRow condition)
    {
        if (SelectedTransition is { } row && row.Transition.Conditions.Remove(condition.Condition))
        {
            TransitionChanged();
        }
    }

    /// <summary>Shows every state, or the selected one, whole in a view of the given size.</summary>
    public void FrameSelected(double width, double height)
    {
        List<SetupStateNode> framed = [];
        if (SelectedState is { } selected)
        {
            framed.Add(selected);
        }
        else
        {
            framed.AddRange(States);
        }

        if (framed.Count == 0)
        {
            return;
        }

        double minX = framed.Min(static state => state.X);
        double minY = framed.Min(static state => state.Y);
        double maxX = framed.Max(static state => state.X + SetupStateNode.Width);
        double maxY = framed.Max(static state => state.Y + state.Height);
        View.Frame(minX - GroupMargin, minY - GroupMargin - GroupHeader, maxX + GroupMargin, maxY + GroupMargin, width, height);
    }

    /// <summary>Whether the machine shown has a group of the name holding the state.</summary>
    public bool IsInGroup(string state, string group)
    {
        return Current is { } machine && machine.Groups.TryGetValue(group, out List<string>? members) && members.Contains(state);
    }

    /// <summary>The state whose box holds the canvas point, or null.</summary>
    public SetupStateNode? FindAt(double x, double y)
    {
        for (int index = States.Count - 1; index >= 0; index--)
        {
            SetupStateNode state = States[index];
            if (x >= state.X && x <= state.X + SetupStateNode.Width && y >= state.Y && y <= state.Y + state.Height)
            {
                return state;
            }
        }

        return null;
    }

    /// <summary>Reads the setup again after a change made elsewhere, such as an undo, keeping what was selected where it still is.</summary>
    public void Reload()
    {
        Machines = [.. _setup.Machines.Keys];
        OnPropertyChanged(nameof(Machines));
        if (!_setup.Machines.ContainsKey(Machine))
        {
            Machine = Machines.FirstOrDefault() ?? "";
            return;
        }

        Rebuild();
    }

    private void RenameMachine(string value)
    {
        string name = value.Trim();
        if (name.Length == 0 || name == Machine || _setup.Machines.ContainsKey(name) || !_setup.Machines.ContainsKey(Machine))
        {
            OnPropertyChanged(nameof(MachineName));
            return;
        }

        Dictionary<string, SetupMachine> renamed = [];
        foreach ((string key, SetupMachine kept) in _setup.Machines)
        {
            renamed[key == Machine ? name : key] = kept;
        }

        _setup.Machines = renamed;
        Machines = [.. renamed.Keys];
        OnPropertyChanged(nameof(Machines));
        Machine = name;
        _edited();
    }

    partial void OnMachineChanged(string value)
    {
        OnPropertyChanged(nameof(MachineName));
        OnPropertyChanged(nameof(MachineScope));
        SetSelectedState(null);
        ShowTransition(null);
        Rebuild();
    }

    private void Rebuild()
    {
        string? selected = SelectedState?.Name;
        SetupTransition? transition = SelectedTransition?.Transition;
        States.Clear();
        Comments.Clear();
        if (Current is { } machine)
        {
            string scope = machine.Scope.Length > 0 ? machine.Scope : Machine;
            string entry = machine.Entry.Length > 0 ? machine.Entry : machine.States.Keys.FirstOrDefault() ?? "";
            foreach ((string name, SetupState state) in machine.States)
            {
                IReadOnlyList<SetupStateRow> rows = CreateRows(name, state);
                string kind = FindKind(machine, name);
                SetupStateNode node = new(name, state, scope, rows) { IsEntry = name == entry, Kind = kind };
                States.Add(node);
            }

            foreach (SetupComment comment in machine.Comments)
            {
                Comments.Add(new SetupCommentNode(comment, _edited));
            }
        }

        Layout();
        SetSelectedState(selected is null ? null : Find(selected));
        SetupTransitionRow? row = Transitions.FirstOrDefault(candidate => ReferenceEquals(candidate.Transition, transition));
        if (row is null && transition is not null && Current is { } current && current.Transitions.Contains(transition))
        {
            row = CreateRow(transition);
        }

        ShowTransition(row);
    }

    /// <summary>An action when a transition leaves it once its play is done, a tag's state when every way in asks for a tag, else a loop.</summary>
    private static string FindKind(SetupMachine machine, string name)
    {
        bool action = machine.Transitions.Any(transition => transition.From == name && transition.Conditions.Any(static condition => condition is StateDoneCondition));
        if (action)
        {
            return "SetupAction";
        }

        SetupTransition[] entering = [.. machine.Transitions.Where(transition => transition.To == name)];
        bool tagged = entering.Length > 0 && entering.All(static transition => transition.Conditions.Any(static condition => condition is AnimationTagCondition { Invert: false }));
        return tagged ? "SetupTag" : "SetupLoop";
    }

    /// <summary>The variations of the state's motion, in the maps' order, else what it plays or does.</summary>
    private IReadOnlyList<SetupStateRow> CreateRows(string name, SetupState state)
    {
        if (state.Plays.Length > 0)
        {
            string file = Path.GetFileNameWithoutExtension(state.Plays);
            return [new SetupStateRow(file, "plays", false)];
        }

        string motion = state.Motion.Length > 0 ? state.Motion : name;
        List<SetupStateRow> rows = [];
        foreach (MotionMapFile map in _motions().Maps)
        {
            if (!map.Motions.TryGetValue(motion, out List<MotionEntry>? entries))
            {
                continue;
            }

            foreach (MotionEntry entry in entries)
            {
                string tags = entry.Tags.Count > 0 ? string.Join(", ", entry.Tags.Select(static tag => SetupTags.Name(tag))) : SetupStateRow.Default;
                rows.Add(new SetupStateRow(entry.Name, tags, true));
            }
        }

        if (rows.Count > 0)
        {
            return rows;
        }

        rows.Add(new SetupStateRow("Motion", motion, false, "Data"));
        if (state.WhenBusy == WhenBusy.Queue)
        {
            rows.Add(new SetupStateRow("When busy", "Queue", false, "Clock"));
        }

        return rows;
    }

    /// <summary>Places the groups round their states and the arrows between them.</summary>
    private void Layout()
    {
        Groups.Clear();
        Arrows.Clear();
        if (Current is not { } machine)
        {
            BoxesChanged?.Invoke();
            return;
        }

        foreach ((string name, List<string> members) in machine.Groups)
        {
            SetupStateNode[] inside = [.. members.Select(Find).OfType<SetupStateNode>()];
            if (inside.Length == 0)
            {
                continue;
            }

            double minX = inside.Min(static state => state.X) - GroupMargin;
            double minY = inside.Min(static state => state.Y) - GroupMargin - GroupHeader;
            double maxX = inside.Max(static state => state.X + SetupStateNode.Width) + GroupMargin;
            double maxY = inside.Max(static state => state.Y + state.Height) + GroupMargin;
            Groups.Add(new SetupGroupBox(name, minX, minY, maxX - minX, maxY - minY));
        }

        // The cards are placed before the arrows join the canvas, which reads them as each arrives.
        Dictionary<SetupArrow, (string, string)> ends = [];
        List<SetupArrow> arrows = [];
        foreach (SetupTransition transition in machine.Transitions)
        {
            if (CreateArrow(machine, transition) is { } arrow)
            {
                arrows.Add(arrow);
                string from = Outer(machine, transition.From, transition.To);
                string to = Outer(machine, transition.To, transition.From);
                ends[arrow] = string.CompareOrdinal(from, to) <= 0 ? (from, to) : (to, from);
            }
        }

        ShareCards(arrows, ends);
        foreach (SetupArrow arrow in arrows)
        {
            arrow.IsSelected = SelectedTransition is { } selected && ReferenceEquals(arrow.Transition, selected.Transition);
            Arrows.Add(arrow);
        }

        BoxesChanged?.Invoke();
    }

    /// <summary>Gives the arrows between the same two states one card, on the uppermost, halfway between their middles.</summary>
    private static void ShareCards(List<SetupArrow> arrows, Dictionary<SetupArrow, (string, string)> ends)
    {
        foreach (IGrouping<(string, string), SetupArrow> between in arrows.GroupBy(arrow => ends[arrow]))
        {
            SetupArrow[] card = [.. between.OrderBy(static arrow => arrow.Middle.Y)];
            double x = card.Average(static arrow => arrow.Middle.X);
            double y = card.Average(static arrow => arrow.Middle.Y);
            for (int index = 0; index < card.Length; index++)
            {
                card[index].Card = index == 0 ? card : [];
                card[index].IsLaterRow = index > 0;
            }

            card[0].CardMiddle = new FlowPoint(x, y);
        }
    }

    private SetupArrow? CreateArrow(SetupMachine machine, SetupTransition transition)
    {
        string fromName = Outer(machine, transition.From, transition.To);
        string toName = Outer(machine, transition.To, transition.From);
        if (FindBox(fromName) is not { } from || FindBox(toName) is not { } to)
        {
            return null;
        }

        bool rightward = to.X + (to.Width / 2) >= from.X + (from.Width / 2);
        double offset = 0;
        if (GoesBothWays(machine, fromName, toName))
        {
            offset = rightward ? -PairGap / 2 : PairGap / 2;
        }

        double startX = rightward ? from.X + from.Width : from.X;
        double endX = rightward ? to.X : to.X + to.Width;
        double startY = Facing(from, to) + offset;
        double endY = Facing(to, from) + offset;
        string label = SetupLabels.Describe(_types, transition);
        return new SetupArrow(transition, label, new FlowPoint(startX, startY), new FlowPoint(endX, endY));
    }

    /// <summary>Where an arrow's end is drawn: a grouped state's group, when the other end is outside it, so arrows meet the group's edge.</summary>
    private static string Outer(SetupMachine machine, string end, string other)
    {
        foreach ((string group, List<string> members) in machine.Groups)
        {
            if (members.Contains(end) && other != group && !members.Contains(other))
            {
                return group;
            }
        }

        return end;
    }

    /// <summary>The height on a box's side an arrow to another box leaves from: level with the other box's middle where it can be.</summary>
    private static double Facing(CanvasBox box, CanvasBox other)
    {
        double wanted = other.Y + (other.Height / 2);
        double top = box.Y + Math.Min(20, box.Height / 2);
        double bottom = box.Y + box.Height - Math.Min(20, box.Height / 2);
        return Math.Clamp(wanted, top, bottom);
    }

    private static bool GoesBothWays(SetupMachine machine, string from, string to)
    {
        return machine.Transitions.Any(other => Outer(machine, other.From, other.To) == to && Outer(machine, other.To, other.From) == from);
    }

    private CanvasBox? FindBox(string name)
    {
        if (Find(name) is { } state)
        {
            return new CanvasBox(state.X, state.Y, SetupStateNode.Width, state.Height, false);
        }

        if (Groups.FirstOrDefault(group => group.Name == name) is { } box)
        {
            return new CanvasBox(box.X, box.Y, box.Width, box.Height, false);
        }

        return null;
    }

    private void SetSelectedState(SetupStateNode? state)
    {
        if (SelectedState is { } previous)
        {
            previous.IsSelected = false;
        }

        if (state is not null)
        {
            state.IsSelected = true;
        }

        SelectedState = state;
        ListTransitions();
        BoxesChanged?.Invoke();
    }

    private void ShowTransition(SetupTransitionRow? row)
    {
        SelectedTransition = row;
        foreach (SetupArrow arrow in Arrows)
        {
            arrow.IsSelected = row is not null && ReferenceEquals(arrow.Transition, row.Transition);
        }

        Conditions = row is null ? [] : [.. row.Transition.Conditions.Select(condition => new SetupConditionRow(_types, condition, TransitionChanged))];
    }

    private void ListTransitions()
    {
        if (SelectedState is not { } state || Current is not { } machine)
        {
            Transitions = [];
            GroupNote = "";
            return;
        }

        HashSet<string> leaves = [state.Name];
        foreach ((string group, List<string> members) in machine.Groups)
        {
            if (members.Contains(state.Name))
            {
                leaves.Add(group);
            }
        }

        List<SetupTransitionRow> rows = [];
        foreach (SetupTransition transition in machine.Transitions)
        {
            if (leaves.Contains(transition.From))
            {
                rows.Add(CreateRow(transition));
            }
        }

        Transitions = rows;
        IEnumerable<IGrouping<string, SetupTransitionRow>> fromGroups = rows.Where(static row => row.IsFromGroup).GroupBy(static row => row.Transition.From);
        List<string> notes = [];
        foreach (IGrouping<string, SetupTransitionRow> group in fromGroups)
        {
            string targets = JoinNames([.. group.Select(static row => row.To)]);
            notes.Add($"{targets} from {group.Key}");
        }

        GroupNote = string.Join("; ", notes);
    }

    private SetupTransitionRow CreateRow(SetupTransition transition)
    {
        bool fromGroup = Current?.Groups.ContainsKey(transition.From) ?? false;
        string label = SetupLabels.Describe(_types, transition);
        return new SetupTransitionRow(transition, transition.To, label, fromGroup);
    }

    private static string JoinNames(IReadOnlyList<string> names)
    {
        if (names.Count <= 1)
        {
            return string.Join("", names);
        }

        string head = string.Join(", ", names.Take(names.Count - 1));
        return $"{head} and {names[^1]}";
    }

    private void Rename(string value)
    {
        string name = value.Trim();
        if (SelectedState is not { } state || Current is not { } machine || name.Length == 0 || name == state.Name)
        {
            return;
        }

        if (machine.States.ContainsKey(name) || machine.Groups.ContainsKey(name))
        {
            OnPropertyChanged(nameof(StateName));
            return;
        }

        string old = state.Name;
        Dictionary<string, SetupState> renamed = [];
        foreach ((string key, SetupState kept) in machine.States)
        {
            renamed[key == old ? name : key] = kept;
        }

        machine.States = renamed;
        if (machine.Entry == old)
        {
            machine.Entry = name;
        }

        foreach (List<string> members in machine.Groups.Values)
        {
            int index = members.IndexOf(old);
            if (index >= 0)
            {
                members[index] = name;
            }
        }

        RenameEnds(machine, old, name);
        SetSelectedState(null);
        Rebuild();
        SetSelectedState(Find(name));
        ShowTransition(Transitions.FirstOrDefault());
        _edited();
    }

    /// <summary>Points the transitions to and from <paramref name="old"/> at <paramref name="name"/>.</summary>
    private static void RenameEnds(SetupMachine machine, string old, string name)
    {
        foreach (SetupTransition transition in machine.Transitions)
        {
            if (transition.From == old)
            {
                transition.From = name;
            }

            if (transition.To == old)
            {
                transition.To = name;
            }
        }
    }

    partial void OnSelectedStateChanged(SetupStateNode? value)
    {
        string plays = value?.State.Plays ?? "";
        PlaysPicker.Current = plays.Length > 0 ? plays : null;
    }

    private void ChoosePlays(string? path) => StatePlays = path ?? "";

    private void ChangeState(Func<SetupState, bool> differs, Action<SetupState> apply)
    {
        if (SelectedState is not { } state || !differs(state.State))
        {
            return;
        }

        apply(state.State);
        Edited();
    }

    private void ChangeTransition(Func<SetupTransition, bool> differs, Action<SetupTransition> apply)
    {
        if (SelectedTransition is not { } row || !differs(row.Transition))
        {
            return;
        }

        apply(row.Transition);
        TransitionChanged();
    }

    private void TransitionChanged()
    {
        SetupTransition? transition = SelectedTransition?.Transition;
        Rebuild();
        if (transition is not null)
        {
            SetupTransitionRow? row = Transitions.FirstOrDefault(candidate => ReferenceEquals(candidate.Transition, transition));
            ShowTransition(row ?? CreateRow(transition));
        }

        OnPropertyChanged(nameof(TransitionHeldFor));
        OnPropertyChanged(nameof(TransitionBlend));
        OnPropertyChanged(nameof(TransitionCurve));
        OnPropertyChanged(nameof(TransitionSync));
        OnPropertyChanged(nameof(TransitionPriority));
        _edited();
    }

    private void Edited()
    {
        Rebuild();
        OnPropertyChanged(nameof(StateMotion));
        OnPropertyChanged(nameof(StatePlays));
        OnPropertyChanged(nameof(StateBlendIn));
        OnPropertyChanged(nameof(StateWhenBusy));
        _edited();
    }

    private static string FreeName(SetupMachine machine, string name)
    {
        string candidate = name;
        int number = 2;
        while (machine.States.ContainsKey(candidate) || machine.Groups.ContainsKey(candidate))
        {
            candidate = $"{name} {number}";
            number++;
        }

        return candidate;
    }
}
