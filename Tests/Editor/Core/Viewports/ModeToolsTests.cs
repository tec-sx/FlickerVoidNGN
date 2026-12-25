using System.Linq;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;
using Straylight.Editor.Core.Tests.Landscape;
using Straylight.Editor.Core.Tools;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Core.Tests.Viewports;

public sealed class ModeToolsTests
{
    private readonly KeyBindings _bindings = new KeyBindings();
    private readonly TestLandscapeTool _river = new TestLandscapeTool("River", new KeyChord(ViewportKey.R));
    private readonly TestLandscapeTool _lake = new TestLandscapeTool("Lake", new KeyChord(ViewportKey.L));
    private readonly TestLandscapeTool _raise = new TestLandscapeTool("Raise", new KeyChord(ViewportKey.U));

    [Fact]
    public void GroupsStandByTheirOrderWhoeverAddsThemFirst()
    {
        ModeTools tools = new ModeTools(_bindings, "Landscape");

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
        ModeTools tools = new ModeTools(_bindings, "Landscape");
        tools.AddGroup("Water", 40, [_river, _lake]);

        _bindings.Get("Landscape.Test.River")!.Chord = new KeyChord(ViewportKey.K, ChordModifiers.Shift);

        tools.Find(ViewportKey.R, ChordModifiers.None).Should().BeNull();
        tools.Find(ViewportKey.K, ChordModifiers.Shift).Should().BeSameAs(_river);
        tools.Find(ViewportKey.L, ChordModifiers.None).Should().BeSameAs(_lake);
        tools.FindGesture(_river).Should().Be("Shift+K");
    }

    [Fact]
    public void TwoModesMayGiveTheSameKeyToToolsOfTheirOwn()
    {
        ModeTools landscape = new ModeTools(_bindings, "Landscape");
        ModeTools paint = new ModeTools(_bindings, "Paint");
        TestLandscapeTool brush = new TestLandscapeTool("Brush", new KeyChord(ViewportKey.R));
        landscape.AddGroup("Water", 40, [_river]);
        paint.AddGroup("Layers", 10, [brush]);

        landscape.Find(ViewportKey.R, ChordModifiers.None).Should().BeSameAs(_river);
        paint.Find(ViewportKey.R, ChordModifiers.None).Should().BeSameAs(brush);
        _bindings.FindClash(_bindings.Get("Paint.Test.Brush")!).Should().BeNull();
    }

    [Fact]
    public void TheBrushHasTheSameKeysInEveryMode()
    {
        KeyBindings bindings = EditorTools.CreateDefault().Bindings;

        bindings.Get(BrushKeys.Smaller)!.Gesture.Should().Be("[");
        bindings.Get(BrushKeys.Larger)!.Gesture.Should().Be("]");
        bindings.Get(BrushKeys.DragSize)!.Gesture.Should().Be("F");
        bindings.Get(BrushKeys.DragStrength)!.Gesture.Should().Be("Shift+F");
        bindings.Sections.Count(section => section == BrushKeys.Section).Should().Be(1);
    }
}
