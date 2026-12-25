using System.Collections.Generic;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Game;

namespace Straylight.Editor.Core.Viewports;

/// <summary>
/// One tool of a <see cref="ToolMode"/>, in a group of its <see cref="ModeTools"/>. The mode gives it the brush, the pointer and the
/// keys while it is in hand; each press to its release is one undo step of the scene.
/// </summary>
public abstract class ModeTool
{
    /// <summary>Its name in code, such as "Water.River"; its key is bound under it in the section of its mode.</summary>
    public abstract string Id { get; }

    public abstract string Name { get; }

    /// <summary>The icon's name in the editor's icons.</summary>
    public abstract string Icon { get; }

    /// <summary>The mode draws the brush's ring for it, shows the Brush card and takes the keys and the wheel that size it.</summary>
    public abstract bool UsesBrush { get; }

    /// <summary>Its key before the person binds another.</summary>
    public virtual KeyChord DefaultKey
    {
        get { return KeyChord.None; }
    }

    /// <summary>What a drag or a click does and what Ctrl and Shift change, for its tooltip and the line at the window's foot.</summary>
    public virtual string Hint
    {
        get { return string.Empty; }
    }

    /// <summary>The view model the Tool tab shows under the Brush card, its view given by a data template; null for none.</summary>
    public virtual object? Panel
    {
        get { return null; }
    }

    /// <summary>Why it can't be taken in this scene and what to do about it, such as a scene without ground; null when it can.</summary>
    public virtual string? FindProblem(ToolMode mode)
    {
        return null;
    }

    /// <summary>Whether it edits the entity, so Tab takes it for a selected one: Road for a path, River for a river.</summary>
    public virtual bool Edits(SceneEntity entity)
    {
        return false;
    }

    public virtual void Chosen(ToolMode mode)
    {
    }

    /// <summary>Another tool or mode was chosen: whatever is open is finished or dropped.</summary>
    public virtual void Left()
    {
    }

    public virtual void PointerPressed(in ToolBrush brush)
    {
    }

    /// <summary>Runs every frame while the tool is in hand, the button held or not.</summary>
    public virtual void Update(in ToolBrush brush)
    {
    }

    public virtual void PointerReleased(in ToolBrush brush)
    {
    }

    /// <summary>A key before the mode's own; true when the tool used it.</summary>
    public virtual bool PressKey(ViewportKey key, ChordModifiers modifiers)
    {
        return false;
    }

    /// <summary>The wheel turned with Ctrl, Shift or Alt held, for a tool without the brush; true when the tool used it.</summary>
    public virtual bool Scroll(float notches, ChordModifiers modifiers)
    {
        return false;
    }

    /// <summary>Escape: true when something was cancelled; otherwise the tool is put down.</summary>
    public virtual bool Cancel()
    {
        return false;
    }

    /// <summary>Adds what the view says at the tool's marks, such as a height or what a drag comes to.</summary>
    public virtual void CollectLabels(List<ArchitectLabel> labels)
    {
    }

    /// <summary>Draws the tool's own marks, after the brush's ring.</summary>
    public virtual void Draw(OverlayBuilder overlay, in ToolBrush brush)
    {
    }

    /// <summary>1 to 9 for a digit's key, which chooses by number; 0 for any other.</summary>
    protected static int FindDigit(ViewportKey key)
    {
        switch (key)
        {
            case ViewportKey.One:
                return 1;
            case ViewportKey.Two:
                return 2;
            case ViewportKey.Three:
                return 3;
            case ViewportKey.Four:
                return 4;
            case ViewportKey.Five:
                return 5;
            case ViewportKey.Six:
                return 6;
            case ViewportKey.Seven:
                return 7;
            case ViewportKey.Eight:
                return 8;
            case ViewportKey.Nine:
                return 9;
            default:
                return 0;
        }
    }
}
