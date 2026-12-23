using System.Linq;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Landscape;

namespace Straylight.Editor.Core.Tests.Landscape;

public sealed class LandscapeToolsTests
{
    private readonly KeyBindings _bindings = new KeyBindings();
    private readonly TestLandscapeTool _river = new TestLandscapeTool("River", new KeyChord(ViewportKey.R));
    private readonly TestLandscapeTool _lake = new TestLandscapeTool("Lake", new KeyChord(ViewportKey.L));
    private readonly TestLandscapeTool _raise = new TestLandscapeTool("Raise", new KeyChord(ViewportKey.U));

    [Fact]
    public void GroupsStandByTheirOrderWhoeverAddsThemFirst()
    {
        LandscapeTools tools = new LandscapeTools(_bindings);

        tools.AddGroup("Water", 40, [_river, _lake]);
        tools.AddGroup("Sculpt", 10, [_raise], nameof(LucideIcons.Mountain));

        tools.Groups.Select(group => group.Name).Should().Equal("Sculpt", "Water");
        tools.Groups[0].Icon.Should().Be(nameof(LucideIcons.Mountain));
        tools.Groups[1].Icon.Should().Be(_river.Icon, "a group without an icon has its first tool's");
        tools.FindGroup(_lake).Should().BeSameAs(tools.Groups[1]);
    }

    [Fact]
    public void AToolsKeyIsInTheSettingsAndCanBeBoundToAnother()
    {
        LandscapeTools tools = new LandscapeTools(_bindings);
        tools.AddGroup("Water", 40, [_river, _lake]);

        _bindings.Get("Landscape.Test.River")!.Chord = new KeyChord(ViewportKey.K, ChordModifiers.Shift);

        tools.Find(ViewportKey.R, ChordModifiers.None).Should().BeNull();
        tools.Find(ViewportKey.K, ChordModifiers.Shift).Should().BeSameAs(_river);
        tools.Find(ViewportKey.L, ChordModifiers.None).Should().BeSameAs(_lake);
        tools.FindGesture(_river).Should().Be("Shift+K");
        _bindings.Get(LandscapeTools.Smaller)!.Gesture.Should().Be("[");
    }
}
