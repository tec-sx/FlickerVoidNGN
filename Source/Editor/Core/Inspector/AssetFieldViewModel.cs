namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// A string naming a content file, such as a mesh, or a tag, chosen from those it may name with an <see cref="AssetPickerViewModel"/>.
/// </summary>
public sealed class AssetFieldViewModel : FieldViewModel
{
    /// <param name="canBeEmpty">Whether none may be chosen where the value takes no null: it is then an empty text.</param>
    public AssetFieldViewModel(IEditableValue property, Func<IReadOnlyList<string>> find, bool canBeEmpty = false)
        : base(property)
    {
        Picker = new AssetPickerViewModel(find, property.AcceptsNull || canBeEmpty, Pick);
    }

    public AssetPickerViewModel Picker { get; }

    protected override void Show(object? value)
    {
        string? name = value as string;
        if (string.IsNullOrEmpty(name))
        {
            name = null;
        }

        Picker.Current = name;
    }

    private void Pick(string? name)
    {
        if (name is null && !Property.AcceptsNull)
        {
            Write(string.Empty);
            return;
        }

        Write(name);
    }
}
