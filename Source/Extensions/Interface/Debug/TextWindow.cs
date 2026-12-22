using System;
using Hexa.NET.ImGui;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>A panel of lines of text, put together anew each frame it is open.</summary>
public abstract class TextWindow : DebugWindow
{
    // One for all, as the page draws one window at a time.
    private static readonly DebugText Text = new DebugText();

    protected TextWindow(string title, string menu)
        : base(title, menu)
    {
    }

    public sealed override void Draw()
    {
        Text.CutTo();
        Write(Text);
        ImGui.TextUnformatted(Text.Bytes);
    }

    protected abstract void Write(DebugText line);
}
