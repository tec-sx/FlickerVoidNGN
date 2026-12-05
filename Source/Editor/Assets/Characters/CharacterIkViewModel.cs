using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The Character tab's IK (board 2): limbs with their root, end and solver; animation-driven targets with where their weight
/// comes from; the look's limits, poses and joint shares; and the feet. Each edit writes only the value changed.
/// </summary>
public sealed partial class CharacterIkViewModel(CharacterDocument document) : ObservableObject
{
    private bool _showing;

    [ObservableProperty]
    public partial IReadOnlyList<CharacterIkRow> Limbs { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLimb), nameof(LimbRoot), nameof(LimbEnd), nameof(LimbSolver))]
    public partial CharacterIkRow? SelectedLimb { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CharacterIkRow> Targets { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTarget), nameof(Target), nameof(WeightFrom), nameof(Weight))]
    public partial CharacterIkRow? SelectedTarget { get; set; }

    public static IReadOnlyList<IkSolver> Solvers { get; } = Enum.GetValues<IkSolver>();

    public static IReadOnlyList<DrivenWeight> WeightSources { get; } = Enum.GetValues<DrivenWeight>();

    public bool HasLimb => Limb is not null;

    public bool HasTarget => DrivenTarget is not null;

    public string LimbRoot
    {
        get => Limb?.Root ?? "";
        set => SetLimb("root", value);
    }

    public string LimbEnd
    {
        get => Limb?.End ?? "";
        set => SetLimb("end", value);
    }

    public IkSolver LimbSolver
    {
        get => Limb?.Solver ?? IkSolver.TwoBone;
        set => SetLimb("solver", value.ToString());
    }

    public string Target
    {
        get => DrivenTarget?.Target ?? "";
        set => SetTarget("target", value);
    }

    public DrivenWeight WeightFrom
    {
        get => DrivenTarget?.WeightFrom ?? DrivenWeight.Joint;
        set => SetTarget("weightFrom", value.ToString());
    }

    public string Weight
    {
        get => DrivenTarget?.Weight ?? "";
        set => SetTarget("weight", value);
    }

    public float Yaw
    {
        get => document.File.Ik.Look.Yaw;
        set => SetIk(value, value == Yaw, "look", "yaw");
    }

    public float Pitch
    {
        get => document.File.Ik.Look.Pitch;
        set => SetIk(value, value == Pitch, "look", "pitch");
    }

    public string Poses
    {
        get => document.File.Ik.Look.Poses;
        set => SetIk(value, value == Poses, "look", "poses");
    }

    /// <summary>The name of the blend space or clip the look poses come from.</summary>
    public string PosesName => Path.GetFileNameWithoutExtension(Poses);

    public ObservableCollection<CharacterShareRow> LookJoints { get; } = [];

    /// <summary>The limbs the feet are, which the Left and Right lists offer.</summary>
    public IReadOnlyList<string> LimbNames { get; private set; } = [];

    public string FeetLeft
    {
        get => document.File.Ik.Feet.Left;
        set => SetIk(value, value == FeetLeft, "feet", "left");
    }

    public string FeetRight
    {
        get => document.File.Ik.Feet.Right;
        set => SetIk(value, value == FeetRight, "feet", "right");
    }

    public bool Lock
    {
        get => document.File.Ik.Feet.Lock;
        set => SetIk(value, value == Lock, "feet", "lock");
    }

    public bool Align
    {
        get => document.File.Ik.Feet.Align;
        set => SetIk(value, value == Align, "feet", "align");
    }

    public bool Pelvis
    {
        get => document.File.Ik.Feet.Pelvis;
        set => SetIk(value, value == Pelvis, "feet", "pelvis");
    }

    private CharacterLimb? Limb => SelectedLimb is { } row ? document.File.Ik.Limbs.GetValueOrDefault(row.Name) : null;

    private CharacterDrivenTarget? DrivenTarget => SelectedTarget is { } row ? document.File.Ik.AnimationDriven.GetValueOrDefault(row.Name) : null;

    /// <summary>Shows the file as it is now, keeping the limb and target chosen where they still are.</summary>
    public void Refresh()
    {
        CharacterIk ik = document.File.Ik;
        string? limb = SelectedLimb?.Name;
        string? target = SelectedTarget?.Name;
        List<CharacterIkRow> limbs = [];
        foreach ((string name, CharacterLimb found) in ik.Limbs)
        {
            limbs.Add(new CharacterIkRow(name, $"{found.Root} to {found.End}", DescribeSolver(found.Solver)));
        }

        List<CharacterIkRow> targets = [];
        foreach ((string name, CharacterDrivenTarget found) in ik.AnimationDriven)
        {
            targets.Add(new CharacterIkRow(name, found.Target, ""));
        }

        Limbs = limbs;
        Targets = targets;
        List<string> limbNames = [.. ik.Limbs.Keys];
        if (!limbNames.SequenceEqual(LimbNames))
        {
            LimbNames = limbNames;
        }

        SelectedLimb = limbs.FirstOrDefault(row => row.Name == limb);
        SelectedTarget = targets.FirstOrDefault(row => row.Name == target);
        _showing = true;
        ShowLookJoints(ik.Look.Joints);
        _showing = false;
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Gives the joint a share of the look; one already turning keeps its share.</summary>
    public void AddLookJoint(string joint)
    {
        if (document.File.Ik.Look.Joints.ContainsKey(joint))
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, 1f, "ik", "look", "joints", joint));
    }

    [RelayCommand]
    private void AddLimb()
    {
        string name = CharacterJson.FindFreeName("Limb", document.File.Ik.Limbs.ContainsKey);
        JsonObject limb = new() { ["root"] = "", ["end"] = "", ["solver"] = nameof(IkSolver.TwoBone) };
        document.Edit(own => CharacterJson.Set(own, limb, "ik", "limbs", name));
        SelectedLimb = Limbs.FirstOrDefault(row => row.Name == name);
    }

    [RelayCommand]
    private void AddTarget()
    {
        string name = CharacterJson.FindFreeName("Target", document.File.Ik.AnimationDriven.ContainsKey);
        JsonObject target = new() { ["target"] = "", ["weightFrom"] = nameof(DrivenWeight.Joint), ["weight"] = "" };
        document.Edit(own => CharacterJson.Set(own, target, "ik", "animationDriven", name));
        SelectedTarget = Targets.FirstOrDefault(row => row.Name == name);
    }

    [RelayCommand]
    private void ChooseSolver(IkSolver solver) => LimbSolver = solver;

    [RelayCommand]
    private void ChooseWeightFrom(DrivenWeight from) => WeightFrom = from;

    private void SetLimb(string property, string? value)
    {
        if (value is null || SelectedLimb is not { } row || Limb is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, "ik", "limbs", row.Name, property));
    }

    private void SetTarget(string property, string? value)
    {
        if (value is null || SelectedTarget is not { } row || DrivenTarget is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, "ik", "animationDriven", row.Name, property));
    }

    /// <summary>Shows the look's joints, keeping the rows while the same joints are listed, so a share being typed keeps its box.</summary>
    private void ShowLookJoints(Dictionary<string, float> joints)
    {
        IEnumerable<string> shown = LookJoints.Select(static row => row.Joint);
        if (shown.SequenceEqual(joints.Keys))
        {
            foreach (CharacterShareRow row in LookJoints)
            {
                row.Share = joints[row.Joint];
            }

            return;
        }

        LookJoints.Clear();
        foreach ((string joint, float share) in joints)
        {
            LookJoints.Add(new CharacterShareRow(joint, share, WriteShare));
        }
    }

    private void SetIk(JsonNode? value, bool same, string section, string property)
    {
        // A list's choice is cleared as its items are made anew; that writes nothing.
        if (same || value is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, "ik", section, property));
    }

    private void WriteShare(CharacterShareRow row)
    {
        if (_showing)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, row.Share, "ik", "look", "joints", row.Joint));
    }

    private static string DescribeSolver(IkSolver solver)
    {
        switch (solver)
        {
            case IkSolver.ThreeBone:
                return "3-bone";
            case IkSolver.Chain:
                return "chain";
            default:
                return "2-bone";
        }
    }
}
