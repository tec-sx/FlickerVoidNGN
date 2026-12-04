using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.Engine.Animation.Characters;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>The Character tab's Jiggle (board 3): the chains by name, and the chosen one's joints, kind, cone and spring.</summary>
public sealed partial class CharacterJiggleViewModel(CharacterDocument document) : ObservableObject
{
    [ObservableProperty]
    public partial IReadOnlyList<CharacterIkRow> Chains { get; private set; } = [];

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasChain), nameof(Joints), nameof(Kind), nameof(ConeAngle), nameof(Damping), nameof(Stiffness), nameof(Length), nameof(Rate))]
    public partial CharacterIkRow? Selected { get; set; }

    public static IReadOnlyList<JiggleKind> Kinds { get; } = Enum.GetValues<JiggleKind>();

    public bool HasChain => Chain is not null;

    public IReadOnlyList<string> Joints => Chain?.Joints ?? [];

    public JiggleKind Kind
    {
        get => Chain?.Kind ?? JiggleKind.Cone;
        set => Set("kind", value.ToString(), value == Kind);
    }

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

    public float Rate
    {
        get => Chain?.Rate ?? 0;
        set => Set("rate", value, value == Rate);
    }

    private CharacterJiggle? Chain => Selected is { } row ? document.File.Jiggle.GetValueOrDefault(row.Name) : null;

    /// <summary>Shows the file as it is now, keeping the chain chosen where it still is.</summary>
    public void Refresh()
    {
        string? chosen = Selected?.Name;
        List<CharacterIkRow> chains = [];
        foreach ((string name, CharacterJiggle chain) in document.File.Jiggle)
        {
            string joints = chain.Joints.Count == 1 ? "1 joint" : $"{chain.Joints.Count} joints";
            chains.Add(new CharacterIkRow(name, joints, chain.Kind.ToString()));
        }

        Chains = chains;
        Selected = chains.FirstOrDefault(row => row.Name == chosen);
        OnPropertyChanged(string.Empty);
    }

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

    [RelayCommand]
    private void ChooseKind(JiggleKind kind) => Kind = kind;

    private void Set(string property, JsonNode? value, bool same)
    {
        if (same || Selected is not { } row || Chain is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, "jiggle", row.Name, property));
    }
}
