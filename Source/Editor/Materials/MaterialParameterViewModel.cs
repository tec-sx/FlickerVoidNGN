using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Assets.Materials;
using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Materials;

/// <summary>A shader field, its source and the switch between an inherited and a local value.</summary>
public sealed class MaterialParameterViewModel : ObservableObject
{
    private readonly MaterialParameterValue _parameter;

    public MaterialParameterViewModel(MaterialParameterValue parameter, FieldViewModel field)
    {
        _parameter = parameter;
        Field = field;
    }

    public FieldViewModel Field { get; }

    public string Label
    {
        get { return Field.Label; }
    }

    public bool IsOverridden
    {
        get { return _parameter.IsOverridden; }
        set
        {
            if (value == IsOverridden)
            {
                return;
            }

            if (value)
            {
                _parameter.Override();
            }
            else
            {
                _parameter.Reset();
            }
        }
    }

    public string Source
    {
        get { return _parameter.Source; }
    }

    public string Origin
    {
        get
        {
            if (IsOverridden)
            {
                return "Overridden";
            }

            return Source == MaterialParameterValue.DefaultSource ? "Default" : "Inherited";
        }
    }

    public string OriginHint
    {
        get
        {
            string source = Source == MaterialParameterValue.DefaultSource ? "the shader default" : Source;
            if (IsOverridden)
            {
                return "Remove the local value and use " + source + ".";
            }

            return "Override " + Label + " with an editable copy from " + source + ".";
        }
    }

    /// <summary>Shows the material's value and whether it overrides it, after an edit.</summary>
    public void Refresh()
    {
        Field.Refresh();
        OnPropertyChanged(nameof(IsOverridden));
        OnPropertyChanged(nameof(Origin));
        OnPropertyChanged(nameof(OriginHint));
    }
}
