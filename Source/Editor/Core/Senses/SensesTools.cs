using Straylight.Editor.Core.Tools;

namespace Straylight.Editor.Core.Senses;

/// <summary>What the Senses extension adds to the editor: the rows whose edits show at once, without loading the scene again.</summary>
public static class SensesTools
{
    public static void Register(EditorTools tools)
    {
        tools.AddLiveKind(SightShape.PerceiverKind);
        tools.AddLiveKind(SightShape.SensesKind);
        tools.AddLiveKind("footsteps");
        tools.AddLiveKind("soundPortal");
        tools.AddLiveKind("soundMask");
        tools.AddLiveKind("sightScreen");
    }
}
