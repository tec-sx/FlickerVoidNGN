using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Props;

/// <summary>What props bring to Greybox: they are picked and shown live as shapes are, shapes become a prop, and props are let fall where they stand.</summary>
public static class PropTools
{
    public const string RowKind = "prop";
    public const string Heading = "Props";
    public const string Make = "Greybox.MakeProp";
    public const string Settle = "Greybox.SettleProps";

    public static void Register(EditorTools tools)
    {
        tools.AddShapeKind(RowKind);
        tools.AddLiveKind(RowKind);
        tools.Bindings.Add(GreyboxTools.Section, "MakeProp", "Make prop", new KeyChord(ViewportKey.P, ChordModifiers.Shift));
        tools.Bindings.Add(GreyboxTools.Section, "SettleProps", "Settle props", new KeyChord(ViewportKey.G, ChordModifiers.Shift));
    }
}
