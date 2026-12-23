using System;
using System.Collections.Generic;
using System.Numerics;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Menus;
using Straylight.Editor.Core.Props;
using Straylight.Editor.Core.Tools;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Viewports;

public sealed partial class ViewportViewModel
{
    private readonly PropShelf _props = new PropShelf();

    /// <summary>Turns the chosen shapes, and those under them, into one prop with a file of its own in their place.</summary>
    public void MakeProp()
    {
        string problem;
        Entity? made = PropMaker.Make(Scene, Selection.Entities, out problem);
        if (made is null)
        {
            Warn(problem);
            return;
        }

        Selection.Select(made);
        Status = "Made " + Scene.ReadText(made, PropTools.RowKind, "file", made.Name) + ".";
    }

    /// <summary>Lets the chosen loose props fall and lie, or all of the scene's when nothing is chosen.</summary>
    public void SettleProps()
    {
        int moved = PropSettler.Settle(Scene, Selection.Entities);
        Status = "Nothing had to settle.";
        if (moved == 1)
        {
            Status = "Settled 1 prop.";
        }
        else if (moved > 1)
        {
            Status = "Settled " + moved + " props.";
        }
    }

    /// <summary>What the right-click menu offers in Greybox: a prop of the chosen shapes, or letting the chosen props lie.</summary>
    internal void AddPropCommands(List<MenuChoice> choices)
    {
        if (!IsGreybox || Selection.Selected is null)
        {
            return;
        }

        if (Scene.HasComponent(Selection.Selected, GreyboxTools.SolidKind))
        {
            choices.Add(new MenuChoice("Make prop", MakeProp, PropTools.Heading, "Perspective", GetGesture(PropTools.Make)));
        }
        else if (Scene.HasComponent(Selection.Selected, PropTools.RowKind))
        {
            choices.Add(new MenuChoice("Settle", SettleProps, PropTools.Heading, "Weld", GetGesture(PropTools.Settle)));
        }
    }

    // The game's props with their pictures, after the shapes.
    private void AddPropChoices(List<MenuChoice> choices, Vector3 point, bool atPivot)
    {
        IReadOnlyList<AddEntry> props = _props.Find(Scene.Game);
        for (int i = 0; i < props.Count; i++)
        {
            AddEntry entry = props[i];
            AddShapeChoice choice = new AddShapeChoice(this, entry, point, atPivot);
            PropPictureOf picture = new PropPictureOf(_props, entry);
            Action run = choice.Run;
            Func<uint[]?> draw = picture.Draw;
            choices.Add(new MenuChoice(entry.Name, run, entry.Heading, entry.Icon) { Picture = draw });
        }
    }

    private bool PropKeyPressed(ViewportKey key, ChordModifiers modifiers)
    {
        KeyBindings bindings = Tools.Bindings;
        if (bindings.Is(PropTools.Make, key, modifiers))
        {
            MakeProp();
            return true;
        }

        if (bindings.Is(PropTools.Settle, key, modifiers))
        {
            SettleProps();
            return true;
        }

        return false;
    }

    /// <summary>The picture of one prop of the menu, drawn when its row shows.</summary>
    private sealed class PropPictureOf
    {
        private readonly PropShelf _shelf;
        private readonly AddEntry _entry;

        public PropPictureOf(PropShelf shelf, AddEntry entry)
        {
            _shelf = shelf;
            _entry = entry;
        }

        public uint[]? Draw()
        {
            return _shelf.FindPicture(_entry);
        }
    }
}
