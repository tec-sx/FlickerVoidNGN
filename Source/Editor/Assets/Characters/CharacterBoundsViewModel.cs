using System.Numerics;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace FlickerVoid.Editor.Assets.Characters;

/// <summary>The Character tab's Bounds (board 5): the joints the bounds hold and how far past them they reach.</summary>
public sealed partial class CharacterBoundsViewModel(CharacterDocument document) : ObservableObject
{
    public IReadOnlyList<string> Include => document.File.Bounds.Include;

    public float ExtendX
    {
        get => document.File.Bounds.Extend.X;
        set => SetExtend(document.File.Bounds.Extend with { X = value });
    }

    public float ExtendY
    {
        get => document.File.Bounds.Extend.Y;
        set => SetExtend(document.File.Bounds.Extend with { Y = value });
    }

    public float ExtendZ
    {
        get => document.File.Bounds.Extend.Z;
        set => SetExtend(document.File.Bounds.Extend with { Z = value });
    }

    public void Refresh() => OnPropertyChanged(string.Empty);

    /// <summary>Adds the joint to those the bounds hold; one already held is left.</summary>
    public void AddJoint(string joint)
    {
        if (Include.Contains(joint))
        {
            return;
        }

        List<string> joints = [.. Include, joint];
        WriteInclude(joints);
    }

    [RelayCommand]
    private void RemoveJoint(string joint)
    {
        List<string> joints = [.. Include];
        if (joints.Remove(joint))
        {
            WriteInclude(joints);
        }
    }

    private void WriteInclude(List<string> joints)
    {
        JsonArray array = [];
        foreach (string joint in joints)
        {
            array.Add(joint);
        }

        document.Edit(own => CharacterJson.Child(own, "bounds")["include"] = array);
    }

    private void SetExtend(Vector3 extend)
    {
        if (extend == document.File.Bounds.Extend)
        {
            return;
        }

        document.Edit(own => CharacterJson.Child(own, "bounds")["extend"] = new JsonArray(extend.X, extend.Y, extend.Z));
    }
}
