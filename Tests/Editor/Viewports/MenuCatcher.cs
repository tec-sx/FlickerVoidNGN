using System.Collections.Generic;

using Straylight.Editor.Core.Menus;
using Straylight.Editor.Viewports;

namespace Straylight.Editor.Tests.Viewports;

/// <summary>Keeps the last menu the mesh tools asked the viewport to open, as the viewport would show it at the mouse.</summary>
internal sealed class MenuCatcher
{
    public MenuCatcher(MeshToolsViewModel tools)
    {
        tools.MenuRequested += Catch;
    }

    public IReadOnlyList<MenuChoice>? Last { get; private set; }

    /// <summary>The names of the last menu's choices, in order.</summary>
    public List<string> GetNames()
    {
        List<string> names = new List<string>();
        if (Last is null)
        {
            return names;
        }

        for (int index = 0; index < Last.Count; index++)
        {
            names.Add(Last[index].Name);
        }

        return names;
    }

    private void Catch(IReadOnlyList<MenuChoice> choices)
    {
        Last = choices;
    }
}
