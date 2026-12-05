using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>
/// The Character tab's Jiggle (board 3): the chains by name; the chosen one headed by its joints, with its kind, cone, spring and
/// rate; and the proxies it collides with.
/// </summary>
public sealed partial class CharacterJiggleViewModel(CharacterDocument document) : ObservableObject
{
    private bool _showing;

    [ObservableProperty]
    public partial IReadOnlyList<CharacterIkRow> Chains { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChain), nameof(Joints), nameof(Heading), nameof(HeadingJoints), nameof(Kind), nameof(ConeAngle), nameof(Damping))]
    [NotifyPropertyChangedFor(nameof(Stiffness), nameof(Length), nameof(IsLengthMixed), nameof(Rate), nameof(IsCone), nameof(IsHalfCone), nameof(IsHinge), nameof(IsSpring))]
    [NotifyPropertyChangedFor(nameof(IsKindChanged), nameof(IsConeAngleChanged), nameof(IsDampingChanged), nameof(IsStiffnessChanged), nameof(IsLengthChanged), nameof(IsRateChanged))]
    public partial CharacterIkRow? Selected { get; set; }

    /// <summary>The character's proxies, ticked where the chosen chain collides with them.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CollidesNote))]
    public partial IReadOnlyList<CharacterProxyRow> Proxies { get; private set; } = [];

    public static IReadOnlyList<JiggleKind> Kinds { get; } = Enum.GetValues<JiggleKind>();

    public bool HasChain => Chain is not null;

    public IReadOnlyList<string> Joints => Chain?.Joints ?? [];

    /// <summary>The chosen chain's card title: how many joints it swings.</summary>
    public string Heading => Joints.Count == 1 ? "1 joint" : $"{Joints.Count} joints";

    /// <summary>The joints the chosen chain swings, in their order, beside its title.</summary>
    public string HeadingJoints => string.Join(", ", Joints);

    /// <summary>How many of the proxies the chosen chain collides with.</summary>
    public string CollidesNote => $"{Proxies.Count(static proxy => proxy.IsTicked)} of {Proxies.Count}";

    public JiggleKind Kind
    {
        get => Chain?.Kind ?? JiggleKind.Cone;
        set => Set("kind", value.ToString(), value == Kind);
    }

    public bool IsCone => Kind == JiggleKind.Cone;

    public bool IsHalfCone => Kind == JiggleKind.HalfCone;

    public bool IsHinge => Kind == JiggleKind.Hinge;

    public bool IsSpring => Kind == JiggleKind.Spring;

    public float ConeAngle
    {
        get => Chain?.ConeAngle ?? 0;
        set => Set("coneAngle", value, value == ConeAngle);
    }

    public float Damping
    {
        get => Chain?.Damping ?? 0;
        set => Set("damping", value, value == Damping);
    }

    public float Stiffness
    {
        get => Chain?.Stiffness ?? 0;
        set => Set("stiffness", value, value == Stiffness);
    }

    public float Length
    {
        get => Chain?.Length ?? 0;
        set => Set("length", value, value == Length);
    }

    /// <summary>Whether each joint swings on its own bone's length, which the Length row shows as Mixed.</summary>
    public bool IsLengthMixed => HasChain && Length == 0;

    public float Rate
    {
        get => Chain?.Rate ?? 0;
        set => Set("rate", value, value == Rate);
    }

    public bool IsKindChanged => IsChanged("kind");

    public bool IsConeAngleChanged => IsChanged("coneAngle");

    public bool IsDampingChanged => IsChanged("damping");

    public bool IsStiffnessChanged => IsChanged("stiffness");

    public bool IsLengthChanged => IsChanged("length");

    public bool IsRateChanged => IsChanged("rate");

    private CharacterJiggle? Chain => Selected is { } row ? document.File.Jiggle.GetValueOrDefault(row.Name) : null;

    /// <summary>Shows the file as it is now, keeping the chain chosen where it still is.</summary>
    public void Refresh()
    {
        string? chosen = Selected?.Name;
        List<CharacterIkRow> chains = [];
        foreach ((string name, CharacterJiggle chain) in document.File.Jiggle)
        {
            string joints = chain.Joints.Count == 1 ? "1 joint" : $"{chain.Joints.Count} joints";
            chains.Add(new CharacterIkRow(name, joints, DescribeKind(chain.Kind)));
        }

        Chains = chains;
        Selected = chains.FirstOrDefault(row => row.Name == chosen);
        ShowProxies();
        OnPropertyChanged(string.Empty);
    }

    partial void OnSelectedChanged(CharacterIkRow? value) => ShowProxies();

    /// <summary>Adds the joint at the chosen chain's end; one already in it is left.</summary>
    public void AddJoint(string joint)
    {
        if (Selected is not { } row || Chain is not { } chain || chain.Joints.Contains(joint))
        {
            return;
        }

        JsonArray joints = [.. chain.Joints.Select(static name => (JsonNode)name), joint];
        document.Edit(own => CharacterJson.Set(own, joints, "jiggle", row.Name, "joints"));
    }

    /// <summary>Renames the chosen chain, when it is the file's own and the name is free.</summary>
    public void RenameChain(string name)
    {
        if (Selected is not { } row || name.Length == 0 || document.File.Jiggle.ContainsKey(name) || document.Inherits("jiggle", row.Name))
        {
            return;
        }

        document.Edit(own =>
        {
            JsonObject chains = CharacterJson.Child(own, "jiggle");
            if (chains[row.Name] is { } found)
            {
                chains.Remove(row.Name);
                chains[name] = found;
            }
        });
        Selected = Chains.FirstOrDefault(found => found.Name == name);
    }

    [RelayCommand]
    private void RemoveJoint(string joint)
    {
        if (Selected is not { } row || Chain is not { } chain || !chain.Joints.Contains(joint))
        {
            return;
        }

        JsonArray joints = [.. chain.Joints.Where(name => name != joint).Select(static name => (JsonNode)name)];
        document.Edit(own => CharacterJson.Set(own, joints, "jiggle", row.Name, "joints"));
    }

    [RelayCommand]
    private void AddChain()
    {
        string name = CharacterJson.FindFreeName("Chain", document.File.Jiggle.ContainsKey);
        JsonObject chain = new() { ["joints"] = new JsonArray(), ["kind"] = nameof(JiggleKind.Cone) };
        document.Edit(own => CharacterJson.Set(own, chain, "jiggle", name));
        Selected = Chains.FirstOrDefault(row => row.Name == name);
    }

    /// <summary>Takes the chosen chain out of the file's own JSON; one the file extends stays.</summary>
    [RelayCommand]
    private void RemoveChain()
    {
        if (Selected is not { } row)
        {
            return;
        }

        document.Edit(own =>
        {
            if (own["jiggle"] is JsonObject chains)
            {
                chains.Remove(row.Name);
            }
        });
    }

    [RelayCommand]
    private void ChooseKind(JiggleKind kind) => Kind = kind;

    /// <summary>Lists the character's proxies, ticked where the chosen chain collides with them, keeping the rows while they are the same.</summary>
    private void ShowProxies()
    {
        IReadOnlyList<string> collides = Chain?.Collides ?? [];
        List<(string Name, CharacterPart Part)> proxies = [];
        foreach ((string name, CharacterPart part) in document.File.Parts)
        {
            if (part.Kind == CharacterPartKind.Proxy)
            {
                proxies.Add((name, part));
            }
        }

        _showing = true;
        IEnumerable<string> shown = Proxies.Select(static row => row.Name);
        IEnumerable<string> names = proxies.Select(static proxy => proxy.Name);
        if (shown.SequenceEqual(names))
        {
            foreach (CharacterProxyRow row in Proxies)
            {
                row.IsTicked = collides.Contains(row.Name);
            }
        }
        else
        {
            List<CharacterProxyRow> rows = [];
            foreach ((string name, CharacterPart part) in proxies)
            {
                string shape = part.Shape == ProxyShape.Sphere ? "sphere" : "capsule";
                rows.Add(new CharacterProxyRow(name, $"{shape} · {part.Joint}", collides.Contains(name), WriteCollides));
            }

            Proxies = rows;
        }

        _showing = false;
        OnPropertyChanged(nameof(CollidesNote));
    }

    private void WriteCollides(CharacterProxyRow row)
    {
        if (_showing || Selected is not { } chain)
        {
            return;
        }

        JsonArray collides = [.. Proxies.Where(static proxy => proxy.IsTicked).Select(static proxy => (JsonNode)proxy.Name)];
        document.Edit(own => CharacterJson.Set(own, collides, "jiggle", chain.Name, "collides"));
    }

    private bool IsChanged(string property) => Selected is { } row && document.IsChanged("jiggle", row.Name, property);

    private void Set(string property, JsonNode? value, bool same)
    {
        if (same || Selected is not { } row || Chain is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, "jiggle", row.Name, property));
    }

    private static string DescribeKind(JiggleKind kind)
    {
        switch (kind)
        {
            case JiggleKind.HalfCone:
                return "Half";
            default:
                return kind.ToString();
        }
    }
}
