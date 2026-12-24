using System.Text.Json.Serialization.Metadata;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Core.Data;

/// <summary>One object of a data list, such as a fragment, with its form; a line that gives a number is called by what it says.</summary>
public sealed class DataListItemViewModel : ObservableObject
{
    private readonly Action _edited;

    public DataListItemViewModel(DataListViewModel list, string kind, object item, JsonTypeInfo typeInfo, Action edited, FindContentFiles? files)
    {
        _edited = edited;
        List = list;
        Form = new DataObjectViewModel(kind, item, typeInfo, HandleEdited, files);
    }

    public DataListViewModel List { get; }

    public DataObjectViewModel Form { get; }

    public string Title
    {
        get
        {
            string said = List.Write(Form.Target);
            if (said.Length == 0)
            {
                return Form.Title;
            }

            return said;
        }
    }

    private void HandleEdited()
    {
        _edited();
        OnPropertyChanged(nameof(Title));
    }
}
