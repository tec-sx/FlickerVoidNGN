using System.Globalization;
using System.Text;

using CommunityToolkit.Mvvm.ComponentModel;

using FlickerVoid.EditorLegacy.Assets.Characters.Prototypes;

namespace FlickerVoid.EditorLegacy.Assets.Characters;

/// <summary>A generated take in the New character popover: made with the character, or left out.</summary>
public sealed partial class NewCharacterTakeRow(PrototypeTake take, bool included, Action changed) : ObservableObject
{
    public string Name => take.Name;

    /// <summary>The take's name in words: Take off for TakeOff.</summary>
    public string Label { get; } = ToWords(take.Name);

    /// <summary>The take's speed over the ground when it moves, else its length: <c>1.4 m/s</c>, <c>4.00 s</c>.</summary>
    public string Detail { get; } = Describe(take);

    [ObservableProperty]
    public partial bool IsIncluded { get; set; } = included;

    partial void OnIsIncludedChanged(bool value) => changed();

    private static string ToWords(string name)
    {
        StringBuilder words = new();
        for (int index = 0; index < name.Length; index++)
        {
            char letter = name[index];
            if (index > 0 && char.IsUpper(letter))
            {
                words.Append(' ');
                letter = char.ToLowerInvariant(letter);
            }

            words.Append(letter);
        }

        return words.ToString();
    }

    private static string Describe(PrototypeTake take)
    {
        if (take.Speed > 0)
        {
            return string.Create(CultureInfo.InvariantCulture, $"{take.Speed:0.0} m/s");
        }

        return string.Create(CultureInfo.InvariantCulture, $"{take.Duration:0.00} s");
    }
}
