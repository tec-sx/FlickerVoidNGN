using System.Collections.ObjectModel;
using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using FlickerVoid.EngineLegacy.Animation.Characters;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>The Character tab's Impulses (board 5): the pushes by name, and the chosen one's joints in turn with weights and delays.</summary>
public sealed partial class CharacterImpulsesViewModel(CharacterDocument document) : ObservableObject
{
    private const float MillisecondsASecond = 1000;

    private bool _showing;

    [ObservableProperty]
    public partial IReadOnlyList<CharacterImpulseRow> Rows { get; private set; } = [];

    [ObservableProperty]
    public partial CharacterImpulseRow? Selected { get; set; }

    public ObservableCollection<CharacterImpulseJointRow> Joints { get; } = [];

    /// <summary>Shows the file as it is now, keeping the impulse chosen where it still is.</summary>
    public void Refresh()
    {
        string? chosen = Selected?.Name;
        List<CharacterImpulseRow> rows = [];
        foreach ((string name, CharacterImpulse impulse) in document.File.Impulses)
        {
            string detail = Describe(impulse.Joints.Count);
            rows.Add(new CharacterImpulseRow(name, detail));
        }

        Rows = rows;
        Selected = rows.FirstOrDefault(row => row.Name == chosen);
        ShowJoints();
    }

    /// <summary>Adds an impulse with no joints, named Impulse (numbered when taken), and chooses it.</summary>
    [RelayCommand]
    private void AddImpulse()
    {
        string name = "Impulse";
        for (int number = 2; document.File.Impulses.ContainsKey(name); number++)
        {
            name = $"Impulse {number}";
        }

        document.Edit(own => CharacterJson.Child(own, "impulses")[name] = new JsonObject { ["joints"] = new JsonArray() });
        Selected = Rows.FirstOrDefault(row => row.Name == name);
    }

    /// <summary>Renames the chosen impulse; a name taken or empty is refused.</summary>
    public void Rename(string name)
    {
        string trimmed = name.Trim();
        if (Selected is not { } row || trimmed.Length == 0 || document.File.Impulses.ContainsKey(trimmed) || document.Inherits("impulses", row.Name))
        {
            return;
        }

        CharacterImpulse impulse = document.File.Impulses[row.Name];
        document.Edit(own =>
        {
            JsonObject impulses = CharacterJson.Child(own, "impulses");
            impulses.Remove(row.Name);
            impulses[trimmed] = ToJson(impulse.Joints);
        });
        Selected = Rows.FirstOrDefault(found => found.Name == trimmed);
    }

    /// <summary>Adds the joint after the chosen impulse's last, at full weight, 20 ms after it.</summary>
    public void AddJoint(string joint)
    {
        if (Selected is not { } row)
        {
            return;
        }

        List<CharacterImpulseJoint> joints = [.. document.File.Impulses[row.Name].Joints];
        float delay = 0;
        if (joints.Count > 0)
        {
            delay = joints[^1].Delay + 0.02f;
        }

        joints.Add(new CharacterImpulseJoint { Joint = joint, Weight = 1, Delay = delay });
        document.Edit(own => CharacterJson.Child(own, "impulses")[row.Name] = ToJson(joints));
    }

    partial void OnSelectedChanged(CharacterImpulseRow? value) => ShowJoints();

    private void ShowJoints()
    {
        _showing = true;
        List<CharacterImpulseJoint> joints = [];
        if (Selected is { } row && document.File.Impulses.TryGetValue(row.Name, out CharacterImpulse? impulse))
        {
            joints = impulse.Joints;
        }

        // The rows stay while the same joints are listed, so a weight or delay being typed keeps its box.
        IEnumerable<string> shown = Joints.Select(static joint => joint.Joint);
        IEnumerable<string> listed = joints.Select(static joint => joint.Joint);
        if (Joints.Count > 0 && shown.SequenceEqual(listed))
        {
            for (int index = 0; index < joints.Count; index++)
            {
                Joints[index].Weight = joints[index].Weight;
                Joints[index].DelayMs = joints[index].Delay * MillisecondsASecond;
            }

            _showing = false;
            return;
        }

        Joints.Clear();
        foreach (CharacterImpulseJoint joint in joints)
        {
            Joints.Add(new CharacterImpulseJointRow(joint.Joint, joint.Weight, joint.Delay * MillisecondsASecond, WriteJoints));
        }

        _showing = false;
    }

    private void WriteJoints()
    {
        if (_showing || Selected is not { } row)
        {
            return;
        }

        List<CharacterImpulseJoint> joints = [];
        foreach (CharacterImpulseJointRow joint in Joints)
        {
            joints.Add(new CharacterImpulseJoint { Joint = joint.Joint, Weight = joint.Weight, Delay = joint.DelayMs / MillisecondsASecond });
        }

        document.Edit(own => CharacterJson.Child(own, "impulses")[row.Name] = ToJson(joints));
    }

    private static JsonObject ToJson(List<CharacterImpulseJoint> joints)
    {
        JsonArray array = [];
        foreach (CharacterImpulseJoint joint in joints)
        {
            array.Add(new JsonObject { ["joint"] = joint.Joint, ["weight"] = joint.Weight, ["delay"] = joint.Delay });
        }

        return new JsonObject { ["joints"] = array };
    }

    private static string Describe(int joints)
    {
        if (joints == 1)
        {
            return "1 joint";
        }

        return $"{joints} joints";
    }
}
