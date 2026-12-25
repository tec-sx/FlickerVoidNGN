using System.Text.Json.Nodes;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>
/// A property the inspector has no editor for, shown as it would be written in a scene file; a list of lists, such as a solid's
/// points and faces, by its count ("16 points"), as the old editor showed a shaped solid.
/// </summary>
public sealed partial class ReadOnlyFieldViewModel(IEditableValue property) : FieldViewModel(property)
{
    [ObservableProperty]
    public partial string Text { get; set; } = "";

    protected override void Show(object? value)
    {
        JsonArray? array = value as JsonArray;
        if (array is not null && IsLists(array))
        {
            Text = array.Count.ToString(System.Globalization.CultureInfo.InvariantCulture) + " " + Property.Label.ToLowerInvariant();
            return;
        }

        Text = Property.ToJson(value);
    }

    private static bool IsLists(JsonArray array)
    {
        if (array.Count == 0)
        {
            return false;
        }

        for (int index = 0; index < array.Count; index++)
        {
            if (array[index] is not JsonArray)
            {
                return false;
            }
        }

        return true;
    }
}
