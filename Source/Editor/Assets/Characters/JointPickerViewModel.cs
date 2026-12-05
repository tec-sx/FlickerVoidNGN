using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Lists;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The shared joint picker (boards 2 and 5): the character's joints narrowed by a mask's pill and a search, in the skeleton's order,
/// each beside its parent, the ones already in what opened it marked; the joint rows and lists of the Character and Clip tabs open it.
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

    /// <summary>Marks the joints already in what opens the picker, with the text shown in place of their parents.</summary>
    public void Mark(IEnumerable<string> joints, string text)
    {
        _marked.Clear();
        _marked.UnionWith(joints);
        _markText = text;
        Narrow();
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

        List<string> joints = [];
        List<JointPickerRow> rows = [];
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            bool shown = inMask is null || inMask.Contains(joint.Name);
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
}
