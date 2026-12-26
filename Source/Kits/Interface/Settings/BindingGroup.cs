using Straylight.Framework.Elements.Models;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>A column of KEY BINDINGS: the actions read in one input context, under its name, such as WORLD.</summary>
public sealed partial class BindingGroup : ViewModel
{
    public BindingGroup(LocalizedText title, BindingLine[] lines)
    {
        Title = title;
        Lines = lines;
    }

    public LocalizedText Title { get; }

    public BindingLine[] Lines { get; }
}
