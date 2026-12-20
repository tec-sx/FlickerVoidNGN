using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Tests.Input;

public sealed class KeyBindingsTests
{
    [Fact]
    public void AKeyStartsTheActionOfItsSectionWithExactlyTheModifiersBound()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();

        KeyBinding? selectAll = bindings.Find(ViewportBindings.Viewport, ViewportKey.A, ChordModifiers.None);
        KeyBinding? selectNone = bindings.Find(ViewportBindings.Viewport, ViewportKey.A, ChordModifiers.Alt);
        KeyBinding? withShift = bindings.Find(ViewportBindings.Viewport, ViewportKey.A, ChordModifiers.Shift);
        KeyBinding? extrude = bindings.Find(ViewportBindings.Mesh, ViewportKey.E, ChordModifiers.None);
        KeyBinding? bevel = bindings.Find(ViewportBindings.Mesh, ViewportKey.B, ChordModifiers.Ctrl);
        KeyBinding? bare = bindings.Find(ViewportBindings.Mesh, ViewportKey.B, ChordModifiers.None);

        selectAll!.Id.Should().Be(ViewportBindings.SelectAll);
        selectNone!.Id.Should().Be(ViewportBindings.SelectNone);
        withShift.Should().BeNull();
        extrude!.Id.Should().Be(ViewportBindings.Extrude);
        bevel!.Id.Should().Be(ViewportBindings.Bevel);
        bare.Should().BeNull();
        bindings.Sections.Should().Equal(ViewportBindings.Viewport, ViewportBindings.Mesh);
    }

    [Fact]
    public void TheViewportStartsWithBlendersKeys()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();

        bindings.Get(ViewportBindings.Edit)!.Chord.ToString().Should().Be("Tab");
        bindings.Get(ViewportBindings.SwitchMode)!.Chord.ToString().Should().Be("Ctrl+Tab");
        bindings.Get(ViewportBindings.Hide)!.Chord.ToString().Should().Be("H");
        bindings.Get(ViewportBindings.HideUnselected)!.Chord.ToString().Should().Be("Shift+H");
        bindings.Get(ViewportBindings.Reveal)!.Chord.ToString().Should().Be("Alt+H");
        bindings.Get(ViewportBindings.InvertSelection)!.Chord.ToString().Should().Be("Ctrl+I");
        bindings.Get(ViewportBindings.Duplicate)!.Chord.ToString().Should().Be("Shift+D");
        bindings.Get(ViewportBindings.Frame)!.Chord.ToString().Should().Be("Numpad .");
        bindings.Get(ViewportBindings.FrameAll)!.Chord.ToString().Should().Be("Home");
        bindings.Get(ViewportBindings.GameView)!.Chord.ToString().Should().Be("Numpad 0");
        bindings.Get(ViewportBindings.LoopCut)!.Chord.ToString().Should().Be("Ctrl+R");
        bindings.Get(ViewportBindings.Weld)!.Chord.ToString().Should().Be("M");
        bindings.Get(ViewportBindings.SeeThrough)!.Chord.ToString().Should().Be("Alt+Z");
        bindings.Get(ViewportBindings.Move)!.Chord.HasKey.Should().BeFalse("the gizmo's tools are on the rail");
        ViewportBindings.IsDelete(bindings, ViewportKey.X, ChordModifiers.None).Should().BeTrue();
        ViewportBindings.IsDelete(bindings, ViewportKey.Delete, ChordModifiers.None).Should().BeTrue();
    }

    [Fact]
    public void AChangedKeyIsKeptAndOnlyChangesAreWritten()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        KeyBinding extrude = bindings.Get(ViewportBindings.Extrude)!;
        int changed = 0;
        bindings.Changed += delegate { changed++; };

        bindings.Set(extrude, new KeyChord(ViewportKey.E, ChordModifiers.Ctrl | ChordModifiers.Shift));
        Dictionary<string, string> written = bindings.WriteChanges();

        changed.Should().Be(1);
        bindings.Find(ViewportBindings.Mesh, ViewportKey.E, ChordModifiers.None).Should().BeNull();
        bindings.Find(ViewportBindings.Mesh, ViewportKey.E, ChordModifiers.Ctrl | ChordModifiers.Shift).Should().Be(extrude);
        written.Should().ContainSingle();
        written[ViewportBindings.Extrude].Should().Be("Ctrl+Shift+E");
    }

    [Fact]
    public void ReadChangesSetsKnownBindingsAndLeavesOutTheRest()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        Dictionary<string, string> changes = new Dictionary<string, string>();
        changes.Add(ViewportBindings.Points, "4");
        changes.Add(ViewportBindings.Mirror, "");
        changes.Add("Architect.Wall", "W");
        changes.Add(ViewportBindings.Inset, "Hyper+Q");

        bindings.ReadChanges(changes);

        bindings.Get(ViewportBindings.Points)!.Chord.Key.Should().Be(ViewportKey.Four);
        bindings.Get(ViewportBindings.Mirror)!.Chord.HasKey.Should().BeFalse();
        bindings.Get(ViewportBindings.Inset)!.IsDefault.Should().BeTrue();
        bindings.Get("Architect.Wall").Should().BeNull();
    }

    [Fact]
    public void AClashIsOnlyWithinOneSection()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        KeyBinding inset = bindings.Get(ViewportBindings.Inset)!;
        KeyBinding hide = bindings.Get(ViewportBindings.Hide)!;

        bindings.Set(inset, new KeyChord(ViewportKey.E));

        bindings.FindClash(inset)!.Id.Should().Be(ViewportBindings.Extrude);
        bindings.FindClash(hide).Should().BeNull("H is the viewport's alone");
    }

    [Fact]
    public void ResetPutsEveryDefaultBack()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        KeyBinding bevel = bindings.Get(ViewportBindings.Bevel)!;
        bindings.Set(bevel, KeyChord.None);

        bindings.ResetAll();

        bevel.Chord.ToString().Should().Be("Ctrl+B");
        bindings.WriteChanges().Should().BeEmpty();
    }

    [Fact]
    public void AChordIsWrittenAndReadAsPeopleReadIt()
    {
        KeyChord one = new KeyChord(ViewportKey.One);
        KeyChord ctrlR = new KeyChord(ViewportKey.R, ChordModifiers.Ctrl);
        KeyChord reveal = new KeyChord(ViewportKey.H, ChordModifiers.Shift | ChordModifiers.Alt);
        KeyChord pad = new KeyChord(ViewportKey.NumPadPeriod);
        KeyChord read;

        one.ToString().Should().Be("1");
        ctrlR.ToString().Should().Be("Ctrl+R");
        reveal.ToString().Should().Be("Shift+Alt+H");
        pad.ToString().Should().Be("Numpad .");
        KeyChord.TryParse("Ctrl+R", out read).Should().BeTrue();
        read.SameAs(ctrlR).Should().BeTrue();
        KeyChord.TryParse("Alt+Shift+H", out read).Should().BeTrue();
        read.SameAs(reveal).Should().BeTrue("the held keys may come in any order");
        KeyChord.TryParse("Numpad .", out read).Should().BeTrue();
        read.Key.Should().Be(ViewportKey.NumPadPeriod);
        KeyChord.TryParse("Esc", out read).Should().BeTrue();
        read.Key.Should().Be(ViewportKey.Escape);
    }
}
