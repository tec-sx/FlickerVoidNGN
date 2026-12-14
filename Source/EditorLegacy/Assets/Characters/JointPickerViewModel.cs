using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Lists;
using FlickerVoid.EngineLegacy.Animation.Skeletons;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// The shared joint picker (boards 2 and 5): the character's joints narrowed by a mask's pill and a search, in the skeleton's order,
/// each beside its parent, the ones already in what opened it marked; the joint fields and lists of the Character and Clip tabs open it.
/// A chain's field chooses its root first, then its end among the root and the joints below it.
/// </summary>
public sealed partial class JointPickerViewModel : ObservableObject
{
    /// <summary>The mark of a joint already in a list or chain that opened the picker.</summary>
    public const string ChainMark = "in the chain";

    /// <summary>The mark of the joint a row names already.</summary>
    public const string ChosenMark = "chosen";

    private const string All = "All";

    private readonly HashSet<string> _marked = new(StringComparer.Ordinal);
    private string _markText = ChainMark;

    private readonly Func<SkeletonFile?> _skeleton;

    /// <summary>The root of the chain the picker was opened for, which the End step goes on from.</summary>
    private string? _openRoot;

    public JointPickerViewModel(Func<SkeletonFile?> skeleton)
    {
        _skeleton = skeleton;
        Refresh();
    }

    [ObservableProperty]
    public partial IReadOnlyList<FilterPill> Pills { get; private set; } = [];

    [ObservableProperty]
    public partial FilterPill? Pill { get; set; }

    [ObservableProperty]
    public partial string Search { get; set; } = "";

    [ObservableProperty]
    public partial IReadOnlyList<string> Joints { get; private set; } = [];

    /// <summary>The joints shown, each with its parent or its mark.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<JointPickerRow> Rows { get; private set; } = [];

    /// <summary>What the field that opened the picker holds, which shows a chain's Root and End steps.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChain))]
    public partial JointSelection Selection { get; private set; }

    /// <summary>The chain's root while its end is chosen: only it and the joints below it are shown.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsChoosingEnd), nameof(IsChoosingRoot))]
    public partial string? ChainRoot { get; set; }

    public bool IsChain => Selection == JointSelection.Chain;

    public bool IsChoosingEnd => ChainRoot is not null;

    public bool IsChoosingRoot => ChainRoot is null;

    /// <summary>Reads the skeleton's joints and masks again, keeping the pill chosen where it still is.</summary>
    public void Refresh()
    {
        List<FilterPill> pills = [];
        if (_skeleton() is { } skeleton)
        {
            pills.Add(new FilterPill(All, skeleton.Joints.Count));
            foreach ((string name, SkeletonFileMask mask) in skeleton.Masks)
            {
                HashSet<string> joints = new(StringComparer.Ordinal);
                SkeletonMasks.AddJoints(skeleton, mask, joints);
                pills.Add(new FilterPill(name, joints.Count));
            }
        }

        string? chosen = Pill?.Name;
        Pills = pills;
        Pill = pills.FirstOrDefault(pill => pill.Name == chosen) ?? pills.FirstOrDefault();
        Narrow();
    }

    /// <summary>Opens the picker afresh: every joint, no search.</summary>
    public void Reset()
    {
        Search = "";
        Pill = Pills.FirstOrDefault();
    }

    /// <summary>
    /// Opens the picker for a field holding <paramref name="joints"/>: a chain's from its root (its joints between the first and the
    /// last marked as in it), else with the joints chosen marked.
    /// </summary>
    public void Open(JointSelection selection, IReadOnlyList<string> joints)
    {
        Selection = selection;
        _openRoot = null;
        ChainRoot = null;
        if (selection != JointSelection.Chain)
        {
            Mark(joints, ChosenMark);
            return;
        }

        IReadOnlyList<string> chain = joints;
        if (joints.Count > 1)
        {
            _openRoot = joints[0];
            IReadOnlyList<string> found = FindChain(joints[0], joints[^1]);
            if (found.Count > 0)
            {
                chain = found;
            }
        }
        else if (joints.Count == 1)
        {
            _openRoot = joints[0];
        }

        Mark(chain, ChainMark);
    }

    /// <summary>The joints from <paramref name="root"/> down to <paramref name="end"/>, root first; none when the end is not below the root.</summary>
    public IReadOnlyList<string> FindChain(string root, string end)
    {
        if (_skeleton() is not { } skeleton)
        {
            return [];
        }

        Dictionary<string, string?> parents = new(StringComparer.Ordinal);
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            parents[joint.Name] = joint.Parent;
        }

        List<string> chain = [];
        string? walked = end;
        while (walked is not null && parents.ContainsKey(walked))
        {
            chain.Add(walked);
            if (walked == root)
            {
                chain.Reverse();
                return chain;
            }

            walked = parents[walked];
        }

        return [];
    }

    /// <summary>Marks the joints already in what opens the picker, with the text shown in place of their parents.</summary>
    public void Mark(IEnumerable<string> joints, string text)
    {
        _marked.Clear();
        _marked.UnionWith(joints);
        _markText = text;
        Narrow();
    }

    /// <summary>Leaves the picker as it closes: no chain and no marks, so whatever opens it next starts afresh.</summary>
    public void Close()
    {
        Selection = JointSelection.Single;
        _openRoot = null;
        ChainRoot = null;
        ClearMarks();
    }

    /// <summary>Takes the marks off, as the picker closes.</summary>
    public void ClearMarks()
    {
        if (_marked.Count == 0)
        {
            return;
        }

        _marked.Clear();
        Narrow();
    }

    partial void OnPillChanged(FilterPill? value) => Narrow();

    partial void OnChainRootChanged(string? value) => Narrow();

    /// <summary>Goes back to choosing the chain's root, among every joint.</summary>
    [RelayCommand]
    private void ChooseRootStep() => ChainRoot = null;

    /// <summary>Goes on to choosing the end below the chain's own root, when it has one.</summary>
    [RelayCommand]
    private void ChooseEndStep()
    {
        if (ChainRoot is null && _openRoot is not null)
        {
            ChainRoot = _openRoot;
        }
    }

    partial void OnSearchChanged(string value) => Narrow();

    private void Narrow()
    {
        if (_skeleton() is not { } skeleton)
        {
            Joints = [];
            Rows = [];
            return;
        }

        HashSet<string>? inMask = null;
        if (Pill is { } pill && pill.Name != All && skeleton.Masks.TryGetValue(pill.Name, out SkeletonFileMask? mask))
        {
            inMask = new HashSet<string>(StringComparer.Ordinal);
            SkeletonMasks.AddJoints(skeleton, mask, inMask);
        }

        HashSet<string>? below = null;
        if (ChainRoot is { } root)
        {
            below = FindBelow(skeleton, root);
        }

        List<string> joints = [];
        List<JointPickerRow> rows = [];
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            bool shown = (inMask is null || inMask.Contains(joint.Name)) && (below is null || below.Contains(joint.Name));
            if (!shown || !joint.Name.Contains(Search, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            bool marked = _marked.Contains(joint.Name);
            string note = marked ? _markText : joint.Parent ?? "";
            joints.Add(joint.Name);
            rows.Add(new JointPickerRow(joint.Name, note, marked));
        }

        Joints = joints;
        Rows = rows;
    }

    /// <summary>The root and every joint below it.</summary>
    private static HashSet<string> FindBelow(SkeletonFile skeleton, string root)
    {
        Dictionary<string, List<string>> children = new(StringComparer.Ordinal);
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            if (joint.Parent is not { } parent)
            {
                continue;
            }

            if (!children.TryGetValue(parent, out List<string>? under))
            {
                under = [];
                children[parent] = under;
            }

            under.Add(joint.Name);
        }

        HashSet<string> below = new(StringComparer.Ordinal) { root };
        Queue<string> waiting = new([root]);
        while (waiting.TryDequeue(out string? joint))
        {
            if (!children.TryGetValue(joint, out List<string>? under))
            {
                continue;
            }

            foreach (string child in under)
            {
                if (below.Add(child))
                {
                    waiting.Enqueue(child);
                }
            }
        }

        return below;
    }
}
