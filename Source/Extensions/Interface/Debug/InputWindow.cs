using System;
using Straylight.Framework.Interface.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>Who has the mouse and the keys, the contexts held from the outermost in, and what the actions did in the last frame.</summary>
public sealed class InputWindow : TextWindow
{
    private readonly ActionManager _input;
    private readonly TagRegistry _tags;

    public InputWindow(ActionManager input, TagRegistry tags)
        : base("Input", "Framework")
    {
        _input = input;
        _tags = tags;
    }

    protected override void Write(DebugText line)
    {
        WriteOwner(line, "Mouse: ", _input.Pointer.IsOverInterface);
        WriteOwner(line, "Keys: ", _input.KeyboardCaptured);
        line.Add("Contexts:");
        ReadOnlySpan<Tag> contexts = _input.Contexts;
        for (int i = 0; i < contexts.Length; i++)
        {
            string name = _tags.GetName(contexts[i]);
            line.Add(" ").Add(name);
        }

        line.End();
        InputStatistics statistics = new InputStatistics();
        _input.GetStatistics(ref statistics);
        line.Add("Actions ").Add(statistics.Actions).Add(", bindings ").Add(statistics.Bindings).Add(", events ").Add(statistics.Events).Add(", rays ").Add(statistics.Casts).End();
    }

    private static void WriteOwner(DebugText line, string what, bool interfaceHas)
    {
        string owner = "the world";
        if (interfaceHas)
        {
            owner = "the interface";
        }

        line.Add(what).Add(owner).End();
    }
}
