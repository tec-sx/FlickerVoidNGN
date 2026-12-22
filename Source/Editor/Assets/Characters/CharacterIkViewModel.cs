using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using Straylight.Extensions.Gameplay.Character.Feet;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>
/// The Character tab's IK (board 2): limbs with their root, end and solver; animation-driven targets with where their weight
/// comes from; the look's limits, poses and joint shares; and the feet. Each edit writes only the value changed.
/// </summary>
public sealed partial class CharacterIkViewModel(CharacterDocument document) : ObservableObject
{
    private bool _showing;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLimbs))]
    public partial IReadOnlyList<CharacterIkRow> Limbs { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLimb), nameof(LimbRoot), nameof(LimbEnd), nameof(LimbChain), nameof(LimbSolver), nameof(IsTwoBone), nameof(IsThreeBone), nameof(IsChain))]
    [NotifyPropertyChangedFor(nameof(IsLimbRootChanged), nameof(IsLimbEndChanged), nameof(IsLimbChainChanged), nameof(IsLimbSolverChanged))]
    public partial CharacterIkRow? SelectedLimb { get; set; }

    [ObservableProperty]
    public partial IReadOnlyList<CharacterIkRow> Targets { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasTarget), nameof(Target), nameof(WeightFrom), nameof(Weight), nameof(WeightLabel), nameof(IsWeightJoint), nameof(IsWeightCurve))]
    [NotifyPropertyChangedFor(nameof(IsTargetChanged), nameof(IsWeightFromChanged), nameof(IsWeightChanged))]
    public partial CharacterIkRow? SelectedTarget { get; set; }

    public static IReadOnlyList<IkSolver> Solvers { get; } = Enum.GetValues<IkSolver>();

    public static IReadOnlyList<DrivenWeight> WeightSources { get; } = Enum.GetValues<DrivenWeight>();

    public bool HasLimb => Limb is not null;

    /// <summary>Whether there is a limb, which the feet name.</summary>
    public bool HasLimbs => Limbs.Count > 0;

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

    /// <summary>The chosen limb's root and end, the first and last of the chain its field sets.</summary>
    public IReadOnlyList<string> LimbChain
    {
        get
        {
            List<string> chain = [];
            if (LimbRoot.Length > 0)
            {
                chain.Add(LimbRoot);
            }

            if (LimbEnd.Length > 0 && LimbEnd != LimbRoot)
            {
                chain.Add(LimbEnd);
            }

            return chain;
        }
        set
        {
            if (value.Count == 0 || SelectedLimb is not { } row || Limb is null)
            {
                return;
            }

            string root = value[0];
            string end = value[^1];
            document.Edit(own =>
            {
                CharacterJson.Set(own, root, "ik", "limbs", row.Name, "root");
                CharacterJson.Set(own, end, "ik", "limbs", row.Name, "end");
            });
        }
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

    public bool IsTwoBone => LimbSolver == IkSolver.TwoBone;

    public bool IsThreeBone => LimbSolver == IkSolver.ThreeBone;

    public bool IsChain => LimbSolver == IkSolver.Chain;

    public bool IsWeightJoint => WeightFrom == DrivenWeight.Joint;

    public bool IsWeightCurve => WeightFrom == DrivenWeight.Curve;

    /// <summary>The weight row's label, after where the weight is read from.</summary>
    public string WeightLabel => IsWeightCurve ? "Weight curve" : "Weight joint";

    public bool IsLimbRootChanged => IsLimbChanged("root");

    public bool IsLimbEndChanged => IsLimbChanged("end");

    public bool IsLimbChainChanged => IsLimbRootChanged || IsLimbEndChanged;

    public bool IsLimbSolverChanged => IsLimbChanged("solver");

    public bool IsTargetChanged => IsTargetValueChanged("target");

    public bool IsWeightFromChanged => IsTargetValueChanged("weightFrom");

    public bool IsWeightChanged => IsTargetValueChanged("weight");

    public bool IsYawChanged => document.IsChanged("ik", "look", "yaw");

    public bool IsPitchChanged => document.IsChanged("ik", "look", "pitch");

    public bool IsEyesChanged => document.IsChanged("ik", "look", "eyes");

    public bool IsPosesChanged => document.IsChanged("ik", "look", "poses");

    public bool IsFeetLeftChanged => document.IsChanged("feet", "left");

    public bool IsFeetRightChanged => document.IsChanged("feet", "right");

    public bool IsFeetFrontLeftChanged => document.IsChanged("feet", "frontLeft");

    public bool IsFeetFrontRightChanged => document.IsChanged("feet", "frontRight");

    public bool IsLockChanged => document.IsChanged("feet", "lock");

    public bool IsAlignChanged => document.IsChanged("feet", "align");

    public bool IsPelvisChanged => document.IsChanged("feet", "pelvis");

    /// <summary>The most the look turns left or right, 0 to 180 degrees.</summary>
    public float Yaw
    {
        get => document.File.Ik.Look.Yaw;
        set
        {
            float yaw = Math.Clamp(value, 0, 180);
            SetIk(yaw, yaw == Yaw, "look", "yaw");
        }
    }

    /// <summary>The most the look turns up or down, 0 to 90 degrees.</summary>
    public float Pitch
    {
        get => document.File.Ik.Look.Pitch;
        set
        {
            float pitch = Math.Clamp(value, 0, 90);
            SetIk(pitch, pitch == Pitch, "look", "pitch");
        }
    }

    public string Poses
    {
        get => document.File.Ik.Look.Poses;
        set => SetIk(value, value == Poses, "look", "poses");
    }

    /// <summary>The name of the blend space or clip the look poses come from.</summary>
    public string PosesName => Path.GetFileNameWithoutExtension(Poses);

    public ObservableCollection<CharacterShareRow> LookJoints { get; } = [];

    /// <summary>The eye joints, which turn last.</summary>
    public IReadOnlyList<string> EyeJoints
    {
        get => document.File.Ik.Look.Eyes;
        set
        {
            if (value.SequenceEqual(EyeJoints))
            {
                return;
            }

            JsonArray written = [.. value.Select(static eye => (JsonNode)eye)];
            document.Edit(own => CharacterJson.Set(own, written, "ik", "look", "eyes"));
        }
    }

    /// <summary>The eye joints as the Eyes row shows them: their names, empty for none.</summary>
    public string Eyes => string.Join(", ", EyeJoints);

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

    /// <summary>A four-legged character's left foreleg, which stands on the ground as the feet do; empty for two legs.</summary>
    public string FeetFrontLeft
    {
        get => document.File.Ik.Feet.FrontLeft;
        set => SetIk(value, value == FeetFrontLeft, "feet", "frontLeft");
    }

    public string FeetFrontRight
    {
        get => document.File.Ik.Feet.FrontRight;
        set => SetIk(value, value == FeetFrontRight, "feet", "frontRight");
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

    private ActorLimb? Limb => SelectedLimb is { } row ? document.File.Ik.Limbs.GetValueOrDefault(row.Name) : null;

    private ActorDrivenTarget? DrivenTarget => SelectedTarget is { } row ? document.File.Ik.AnimationDriven.GetValueOrDefault(row.Name) : null;

    /// <summary>Shows the file as it is now, keeping the limb and target chosen where they still are.</summary>
    public void Refresh()
    {
        CharacterIk ik = document.File.Ik;
        string? limb = SelectedLimb?.Name;
        string? target = SelectedTarget?.Name;
        List<CharacterIkRow> limbs = [];
        foreach ((string name, ActorLimb found) in ik.Limbs)
        {
            limbs.Add(new CharacterIkRow(name, $"{found.Root} to {found.End}", DescribeSolver(found.Solver)));
        }

        List<CharacterIkRow> targets = [];
        foreach ((string name, ActorDrivenTarget found) in ik.AnimationDriven)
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

    /// <summary>
    /// Renames the chosen limb, when it is the file's own and the name is free; the animation-driven target and the feet that name
    /// it follow it.
    /// </summary>
    public void RenameLimb(string name)
    {
        CharacterIk ik = document.File.Ik;
        if (SelectedLimb is not { } row || name.Length == 0 || ik.Limbs.ContainsKey(name) || document.Inherits("limbs", row.Name))
        {
            return;
        }

        string old = row.Name;
        CharacterFeet feet = ik.Feet;
        string[] footNames = ["left", "right", "frontLeft", "frontRight"];
        string[] footLimbs = [feet.Left, feet.Right, feet.FrontLeft, feet.FrontRight];
        bool driven = ik.AnimationDriven.ContainsKey(old) && !ik.AnimationDriven.ContainsKey(name) && !document.Inherits("animationDriven", old);
        document.Edit(own =>
        {
            JsonObject json = CharacterJson.Child(own, "ik");
            JsonObject limbs = CharacterJson.Child(json, "limbs");
            Move(limbs, old, name);
            if (driven)
            {
                JsonObject targets = CharacterJson.Child(json, "animationDriven");
                Move(targets, old, name);
            }

            for (int foot = 0; foot < footNames.Length; foot++)
            {
                if (footLimbs[foot] == old)
                {
                    CharacterJson.Set(own, name, "feet", footNames[foot]);
                }
            }
        });
        SelectedLimb = Limbs.FirstOrDefault(found => found.Name == name);
    }

    /// <summary>Renames the chosen animation-driven target, when it is the file's own and the name is free.</summary>
    public void RenameTarget(string name)
    {
        if (SelectedTarget is not { } row || name.Length == 0 || document.File.Ik.AnimationDriven.ContainsKey(name) || document.Inherits("animationDriven", row.Name))
        {
            return;
        }

        document.Edit(own =>
        {
            JsonObject ik = CharacterJson.Child(own, "ik");
            JsonObject targets = CharacterJson.Child(ik, "animationDriven");
            Move(targets, row.Name, name);
        });
        SelectedTarget = Targets.FirstOrDefault(found => found.Name == name);
    }

    /// <summary>Takes the chosen limb out of the file's own JSON; one the file extends stays.</summary>
    [RelayCommand]
    private void RemoveLimb()
    {
        if (SelectedLimb is { } row)
        {
            document.Edit(own => Remove(own, "limbs", row.Name));
        }
    }

    /// <summary>Takes the chosen animation-driven target out of the file's own JSON; one the file extends stays.</summary>
    [RelayCommand]
    private void RemoveTarget()
    {
        if (SelectedTarget is { } row)
        {
            document.Edit(own => Remove(own, "animationDriven", row.Name));
        }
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

        // The feet are the Character extension's own block, beside the IK rather than in it.
        if (section == "feet")
        {
            document.Edit(own => CharacterJson.Set(own, value, section, property));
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

    private bool IsLimbChanged(string property) => SelectedLimb is { } row && document.IsChanged("ik", "limbs", row.Name, property);

    private bool IsTargetValueChanged(string property) => SelectedTarget is { } row && document.IsChanged("ik", "animationDriven", row.Name, property);

    private static void Move(JsonObject list, string from, string to)
    {
        if (list[from] is not { } found)
        {
            return;
        }

        list.Remove(from);
        list[to] = found;
    }

    private static void Remove(JsonObject own, string list, string name)
    {
        if (own["ik"] is JsonObject ik && ik[list] is JsonObject entries)
        {
            entries.Remove(name);
        }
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
