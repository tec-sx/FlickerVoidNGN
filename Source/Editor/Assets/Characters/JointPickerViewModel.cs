using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.Editor.Core.Lists;
using FlickerVoid.Engine.Animation.Skeletons;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The shared joint picker (board 5): the character's joints narrowed by a mask's pill and a search, in the skeleton's order; the
/// joint lists of the Character and Clip tabs open it.
/// </summary>
public sealed partial class JointPickerViewModel : ObservableObject
{
    private const string All = "All";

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

    partial void OnPillChanged(FilterPill? value) => Narrow();

    partial void OnSearchChanged(string value) => Narrow();

    private void Narrow()
    {
        if (_skeleton() is not { } skeleton)
        {
            Joints = [];
            return;
        }

        HashSet<string>? inMask = null;
        if (Pill is { } pill && pill.Name != All && skeleton.Masks.TryGetValue(pill.Name, out SkeletonFileMask? mask))
        {
            inMask = new HashSet<string>(StringComparer.Ordinal);
            SkeletonMasks.AddJoints(skeleton, mask, inMask);
        }

        List<string> joints = [];
        foreach (SkeletonFileJoint joint in skeleton.Joints)
        {
            bool shown = inMask is null || inMask.Contains(joint.Name);
            if (shown && joint.Name.Contains(Search, StringComparison.OrdinalIgnoreCase))
            {
                joints.Add(joint.Name);
            }
        }

        Joints = joints;
    }
}
