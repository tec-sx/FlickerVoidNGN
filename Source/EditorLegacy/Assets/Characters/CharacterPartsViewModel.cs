using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EditorLegacy.Core.Inspector;
using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>
/// The character's parts and sockets (board 5): the explorer's list of them, and the chosen one's card, a skin, a mesh on a joint,
/// a proxy or a socket. Every edit writes only the value changed into the file's own JSON.
/// </summary>
public sealed partial class CharacterPartsViewModel(CharacterDocument document) : ObservableObject
{
    private const string PartsKey = "parts";
    private const string SocketsKey = "sockets";

    [ObservableProperty]
    public partial IReadOnlyList<CharacterPartItem> Rows { get; private set; } = [];

    /// <summary>The part or socket whose card the Character tab shows, or null.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsPart), nameof(IsSocket), nameof(Kind), nameof(IsSkin), nameof(IsJoint), nameof(IsProxy), nameof(HasMesh), nameof(Mesh),
        nameof(Joint), nameof(Hides), nameof(OffsetX), nameof(OffsetY), nameof(OffsetZ), nameof(RotationX), nameof(RotationY), nameof(RotationZ),
        nameof(Shape), nameof(IsSphere), nameof(Radius), nameof(Length), nameof(Detail))]
    public partial CharacterPartItem? Selected { get; set; }

    public static IReadOnlyList<CharacterPartKind> Kinds { get; } = Enum.GetValues<CharacterPartKind>();

    public static IReadOnlyList<ProxyShape> Shapes { get; } = Enum.GetValues<ProxyShape>();

    public bool IsPart => Part is not null;

    public bool IsSocket => Socket is not null;

    public CharacterPartKind Kind => Part?.Kind ?? CharacterPartKind.Skin;

    public bool IsSkin => IsPart && Kind == CharacterPartKind.Skin;

    public bool IsJoint => IsPart && Kind == CharacterPartKind.Joint;

    public bool IsProxy => IsPart && Kind == CharacterPartKind.Proxy;

    public bool HasMesh => IsSkin || IsJoint;

    /// <summary>What the card's heading shows beside the name: the joint it is on, else the mesh's file.</summary>
    public string Detail
    {
        get
        {
            if (Socket is { } socket)
            {
                return socket.Joint;
            }

            if (Part is not { } part)
            {
                return "";
            }

            if (part.Kind == CharacterPartKind.Skin)
            {
                return part.Mesh;
            }

            return part.Joint;
        }
    }

    public string Mesh
    {
        get => Part?.Mesh ?? "";
        set => SetPart(value, value == Mesh, "mesh");
    }

    public string Joint
    {
        get => Socket?.Joint ?? Part?.Joint ?? "";
        set => SetValue(value, value == Joint, "joint");
    }

    public IReadOnlyList<string> Hides => Part?.Hides ?? [];

    public float OffsetX
    {
        get => Offset.X;
        set => SetOffset(Offset with { X = value });
    }

    public float OffsetY
    {
        get => Offset.Y;
        set => SetOffset(Offset with { Y = value });
    }

    public float OffsetZ
    {
        get => Offset.Z;
        set => SetOffset(Offset with { Z = value });
    }

    public float RotationX
    {
        get => Angles.X;
        set => SetAngles(Angles with { X = value });
    }

    public float RotationY
    {
        get => Angles.Y;
        set => SetAngles(Angles with { Y = value });
    }

    public float RotationZ
    {
        get => Angles.Z;
        set => SetAngles(Angles with { Z = value });
    }

    public ProxyShape Shape => Part?.Shape ?? ProxyShape.Capsule;

    public bool IsSphere => Shape == ProxyShape.Sphere;

    public float Radius
    {
        get => Part?.Radius ?? 0;
        set => SetPart(value, value == Radius, "radius");
    }

    public float Length
    {
        get => Part?.Length ?? 0;
        set => SetPart(value, value == Length, "length");
    }

    private CharacterPart? Part => Selected is { IsSocket: false } row ? document.File.Parts.GetValueOrDefault(row.Name) : null;

    private CharacterSocket? Socket => Selected is { IsSocket: true } row ? document.File.Sockets.GetValueOrDefault(row.Name) : null;

    private Vector3 Offset => Socket?.Offset ?? Part?.Offset ?? Vector3.Zero;

    private Quaternion Rotation => Socket?.Rotation ?? Part?.Rotation ?? Quaternion.Identity;

    private Vector3 Angles => RotationFieldViewModel.ToAngles(Rotation);

    private string SelectedKey => Selected is { IsSocket: true } ? SocketsKey : PartsKey;

    /// <summary>Lists the parts and sockets again, keeping the one chosen where it still is.</summary>
    public void Refresh()
    {
        CharacterPartItem? chosen = Selected;
        List<CharacterPartItem> rows = [];
        foreach ((string name, CharacterPart part) in document.File.Parts)
        {
            rows.Add(new CharacterPartItem(name, part.Kind.ToString(), IsSocket: false));
        }

        foreach (string name in document.File.Sockets.Keys)
        {
            rows.Add(new CharacterPartItem(name, "socket", IsSocket: true));
        }

        Rows = rows;
        Selected = rows.FirstOrDefault(row => row.Name == chosen?.Name && row.IsSocket == chosen.IsSocket);
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Renames the chosen part or socket, when it is the file's own and the name is free.</summary>
    public void Rename(string name)
    {
        if (Selected is not { } row || name.Length == 0 || name == row.Name)
        {
            return;
        }

        string key = SelectedKey;
        bool taken = row.IsSocket ? document.File.Sockets.ContainsKey(name) : document.File.Parts.ContainsKey(name);
        if (taken || document.Inherits(key, row.Name))
        {
            return;
        }

        bool renamed = false;
        document.Edit(own =>
        {
            if (own[key] is not JsonObject list || list[row.Name] is not { } found)
            {
                return;
            }

            list.Remove(row.Name);
            list[name] = found;
            if (!row.IsSocket)
            {
                MoveLevelMeshes(own, row.Name, name);
            }

            renamed = true;
        });
        if (renamed)
        {
            Selected = Rows.FirstOrDefault(found => found.Name == name && found.IsSocket == row.IsSocket);
        }
    }

    /// <summary>Hides the body region under the chosen skin; one hidden already is left.</summary>
    public void AddHide(string region)
    {
        if (!IsSkin || region.Length == 0 || Hides.Contains(region))
        {
            return;
        }

        List<string> hides = [.. Hides, region];
        WriteHides(hides);
    }

    [RelayCommand]
    private void RemoveHide(string region)
    {
        List<string> hides = [.. Hides];
        if (hides.Remove(region))
        {
            WriteHides(hides);
        }
    }

    [RelayCommand]
    private void AddPart()
    {
        string name = CharacterJson.FindFreeName("Part", document.File.Parts.ContainsKey);
        JsonObject part = new() { ["kind"] = nameof(CharacterPartKind.Skin) };
        document.Edit(own => CharacterJson.Set(own, part, PartsKey, name));
        Selected = Rows.FirstOrDefault(row => row.Name == name && !row.IsSocket);
    }

    [RelayCommand]
    private void AddSocket()
    {
        string name = CharacterJson.FindFreeName("Socket", document.File.Sockets.ContainsKey);
        JsonObject socket = new() { ["joint"] = "" };
        document.Edit(own => CharacterJson.Set(own, socket, SocketsKey, name));
        Selected = Rows.FirstOrDefault(row => row.Name == name && row.IsSocket);
    }

    /// <summary>Takes the chosen part or socket out of the file's own JSON; one the parent gives stays.</summary>
    [RelayCommand]
    private void Remove()
    {
        if (Selected is not { } row)
        {
            return;
        }

        string key = SelectedKey;
        bool inherited = document.Inherits(key, row.Name);
        document.Edit(own =>
        {
            if (own[key] is JsonObject list)
            {
                list.Remove(row.Name);
            }

            if (!row.IsSocket && !inherited)
            {
                MoveLevelMeshes(own, row.Name, null);
            }
        });
    }

    /// <summary>Moves the part's mesh at each of the file's own levels of detail to its new name, or takes it out with none.</summary>
    private static void MoveLevelMeshes(JsonObject own, string from, string? to)
    {
        if (own["lods"] is not JsonArray lods)
        {
            return;
        }

        foreach (JsonNode? lod in lods)
        {
            if (lod?["meshes"] is not JsonObject meshes || meshes[from] is not { } mesh)
            {
                continue;
            }

            meshes.Remove(from);
            if (to is not null)
            {
                meshes[to] = mesh;
            }
        }
    }

    [RelayCommand]
    private void ChooseKind(CharacterPartKind kind) => SetPart(kind.ToString(), kind == Kind, "kind");

    [RelayCommand]
    private void ChooseShape(ProxyShape shape) => SetPart(shape.ToString(), shape == Shape, "shape");

    private void SetPart(JsonNode? value, bool same, string property)
    {
        // A list's choice is cleared as its items are made anew; that writes nothing.
        if (same || value is null || Selected is not { IsSocket: false } row || Part is null)
        {
            return;
        }

        document.Edit(own => CharacterJson.Set(own, value, PartsKey, row.Name, property));
    }

    private void SetValue(JsonNode? value, bool same, string property)
    {
        if (same || value is null || Selected is not { } row || (Part is null && Socket is null))
        {
            return;
        }

        string key = SelectedKey;
        document.Edit(own => CharacterJson.Set(own, value, key, row.Name, property));
    }

    private void SetOffset(Vector3 offset)
    {
        JsonArray array = new(offset.X, offset.Y, offset.Z);
        SetValue(array, offset == Offset, "offset");
    }

    private void SetAngles(Vector3 angles)
    {
        if (angles == Angles)
        {
            return;
        }

        Quaternion rotation = RotationFieldViewModel.FromAngles(angles);
        JsonArray array = new(rotation.X, rotation.Y, rotation.Z, rotation.W);
        SetValue(array, same: false, "rotation");
    }

    private void WriteHides(List<string> hides)
    {
        JsonArray array = [];
        foreach (string region in hides)
        {
            array.Add(region);
        }

        SetPart(array, same: false, "hides");
    }
}
