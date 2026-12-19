using System.Collections.Generic;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Input;

namespace Straylight.Editor.Core.Tests.Input;

public sealed class KeyBindingsTests
{
    [Fact]
    public void AKeyStartsTheActionOfItsSectionWithCtrlAsBound()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();

        KeyBinding? viewport = bindings.Find(ViewportBindings.Viewport, ViewportKey.R, false);
        KeyBinding? mesh = bindings.Find(ViewportBindings.Mesh, ViewportKey.X, false);
        KeyBinding? withCtrl = bindings.Find(ViewportBindings.Viewport, ViewportKey.R, true);

        viewport!.Id.Should().Be(ViewportBindings.Scale);
        mesh!.Id.Should().Be(ViewportBindings.Extrude);
        withCtrl.Should().BeNull();
        bindings.Sections.Should().Equal(ViewportBindings.Viewport, ViewportBindings.Mesh);
    }

    [Fact]
    public void AChangedKeyIsKeptAndOnlyChangesAreWritten()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        KeyBinding extrude = bindings.Get(ViewportBindings.Extrude)!;
        int changed = 0;
        bindings.Changed += delegate { changed++; };

        bindings.Set(extrude, new KeyChord(ViewportKey.E, true));
        Dictionary<string, string> written = bindings.WriteChanges();

        changed.Should().Be(1);
        bindings.Find(ViewportBindings.Mesh, ViewportKey.X, false).Should().BeNull();
        bindings.Find(ViewportBindings.Mesh, ViewportKey.E, true).Should().Be(extrude);
        written.Should().ContainSingle();
        written[ViewportBindings.Extrude].Should().Be("Ctrl+E");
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
        KeyBinding move = bindings.Get(ViewportBindings.Move)!;

        bindings.Set(inset, new KeyChord(ViewportKey.X));

        bindings.FindClash(inset)!.Id.Should().Be(ViewportBindings.Extrude);
        bindings.FindClash(move).Should().BeNull("W is the viewport's alone");
    }

    [Fact]
    public void ResetPutsEveryDefaultBack()
    {
        KeyBindings bindings = KeyBindingsTestsBuilder.Build();
        KeyBinding bevel = bindings.Get(ViewportBindings.Bevel)!;
        bindings.Set(bevel, KeyChord.None);

        bindings.ResetAll();

        bevel.Chord.ToString().Should().Be("B");
        bindings.WriteChanges().Should().BeEmpty();
    }

    [Fact]
    public void AChordIsWrittenAndReadAsPeopleReadIt()
    {
        KeyChord one = new KeyChord(ViewportKey.One);
        KeyChord ctrlR = new KeyChord(ViewportKey.R, true);
        KeyChord read;

        one.ToString().Should().Be("1");
        ctrlR.ToString().Should().Be("Ctrl+R");
        KeyChord.TryParse("Ctrl+R", out read).Should().BeTrue();
        read.SameAs(ctrlR).Should().BeTrue();
        KeyChord.TryParse("Esc", out read).Should().BeTrue();
        read.Key.Should().Be(ViewportKey.Escape);
    }
}
