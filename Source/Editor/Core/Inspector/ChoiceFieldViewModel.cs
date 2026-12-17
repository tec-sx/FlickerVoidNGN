using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>A text value that takes one of a few words, such as a camera's projection, chosen from a dropdown.</summary>
public sealed partial class ChoiceFieldViewModel : FieldViewModel
{
    public ChoiceFieldViewModel(IEditableValue property, string[] words)
        : base(property)
    {
        Options = words;
    }

    public IReadOnlyList<string> Options { get; }

    [ObservableProperty]
    public partial string? Value { get; set; }

    protected override void Show(object? value)
    {
        Value = value as string;
    }

    partial void OnValueChanged(string? value)
    {
        if (value is not null)
        {
            Write(value);
        }
    }
}
