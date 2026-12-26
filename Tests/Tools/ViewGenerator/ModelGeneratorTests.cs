extern alias elements;

using System.Numerics;
using elements::Straylight.Framework.Elements.Models;

namespace Straylight.Tools.ViewGenerator.Tests;

/// <summary>What the build writes for view models, tried as a view does.</summary>
public sealed class ModelGeneratorTests
{
    private readonly ProjectTestsBuilder _project = new ProjectTestsBuilder();

    [Fact]
    public void PropertiesAreReadByNumberWithTheirKinds()
    {
        ViewModel model = _project.WithCode("""
            namespace Game.Pages;
            public enum Weight { Light = 1, Heavy = 5 }
            public sealed partial class Gear : ViewModel
            {
                public bool IsWorn => true;
                public int Count => 3;
                public float Share => 0.5f;
                public Weight Weight => Weight.Heavy;
                public string Name => "Boots";
                public string? Note => null;
                public LocalizedText Title => new LocalizedText("Item.Boots.Name", "Boots", null);
                public Vector2 Place => new Vector2(3, 4);
                public PaintColor Tint => new PaintColor(0x11223344);
                public Gear? Next => null;
                public IReadOnlyList<Gear> Parts { get; } = new Gear[] { };
                public string[] Lines { get; } = new string[] { "a", "b" };
                public object Picture { get; } = new object();
                public DateTime When => default;
                internal int Hidden => 7;
                private int Secret => 8;
            }
            """).Make("Game.Pages.Gear");

        ViewModelType type = model.ModelType;
        type.Name.Should().Be("Game.Pages.Gear");
        type.Properties.Select(property => property.Name + " " + property.Type).Should().Equal(
            "IsWorn Switch", "Count Number", "Share Number", "Weight Choice", "Name Text", "Note Text", "Title Text", "Place Point", "Tint Color",
            "Next Model", "Parts List", "Lines List", "Picture Object", "Hidden Number");
        type.Properties[3].Choices.Should().Equal("Light", "Heavy");
        type.Properties[3].Numbers.Should().Equal(1, 5);
        Read(model, "IsWorn").Number.Should().Be(1);
        Read(model, "Share").Number.Should().Be(0.5);
        Read(model, "Weight").Number.Should().Be(5);
        Read(model, "Name").Object.Should().Be("Boots");
        Read(model, "Note").Type.Should().Be(ViewValueType.Nothing);
        Read(model, "Title").Key.Should().Be("Item.Boots.Name");
        Read(model, "Place").Second.Should().Be(4);
        Read(model, "Next").Type.Should().Be(ViewValueType.Nothing);
        Read(model, "Lines").Object.Should().BeAssignableTo<IReadOnlyList<string>>();
        Read(model, "Picture").Type.Should().Be(ViewValueType.Object);
    }

    [Fact]
    public void WhatCanBeSetIsSetAsItsOwnKind()
    {
        ViewModel model = _project.WithCode("""
            namespace Game;
            public enum Weight : byte { Light, Heavy }
            public sealed partial class Gear : ViewModel
            {
                public bool IsWorn { get; set; }
                public int Count { get; internal set; }
                public float Share { get; set; }
                public Weight Weight { get; set; }
                public string Name { get; set; } = "";
                public Vector2 Place { get; set; }
                public Gear? Next { get; set; }
                public int Fixed { get; private set; }
                public int Made { get; init; }
            }
            """).Make("Game.Gear");
        ViewModelType type = model.ModelType;

        type.Properties.Where(property => !property.IsWritable).Select(property => property.Name).Should().Equal("Fixed", "Made");
        Write(model, "IsWorn", (ref ViewValue value) => value.Set(true)).Number.Should().Be(1);
        Write(model, "Count", (ref ViewValue value) => value.Set(3.0)).Number.Should().Be(3);
        Write(model, "Share", (ref ViewValue value) => value.Set(0.25)).Number.Should().Be(0.25);
        Write(model, "Weight", (ref ViewValue value) => value.SetChoice(1)).Number.Should().Be(1);
        Write(model, "Name", (ref ViewValue value) => value.Set("Boots")).Object.Should().Be("Boots");
        Write(model, "Place", (ref ViewValue value) => value.Set(new Vector2(1, 2))).Second.Should().Be(2);
        Write(model, "Next", (ref ViewValue value) => value.Set(model)).Object.Should().BeSameAs(model);
        Write(model, "Next", (ref ViewValue value) => value.Clear()).Type.Should().Be(ViewValueType.Nothing);
    }

    [Fact]
    public void MethodsRunWithTheItemTheyTake()
    {
        ViewModel model = _project.WithCode("""
            namespace Game;
            public sealed partial class Bag : ViewModel
            {
                public string Done { get; private set; } = "";
                public void Close() { Done = "closed"; }
                internal void Take(Bag bag) { Done = bag.Done + "!"; }
                public void Say(string line) { Done = line; }
                public void Move(int x) { }
                public int Give(Bag a, Bag b) { return 0; }
            }
            """).Make("Game.Bag");
        ViewModelType type = model.ModelType;

        type.Properties.Select(property => property.Name).Should().Equal("Done", "Close", "Take", "Say");
        type.Run(model, type.Find("Close"), null);
        Read(model, "Done").Object.Should().Be("closed");
        type.Run(model, type.Find("Take"), model);
        Read(model, "Done").Object.Should().Be("closed!");
        type.Run(model, type.Find("Say"), "hello");
        Read(model, "Done").Object.Should().Be("hello");
    }

    [Fact]
    public void AClassHasWhatItDerivesFromAndSaysAnew()
    {
        ViewModel model = _project.WithCode("""
            namespace Game;
            public abstract class Page : ViewModel
            {
                public string Title => "Page";
                public virtual string Note => "Page";
                public abstract int Count { get; }
                public void Close() { }
            }
            public sealed partial class Gear : Page
            {
                public override string Note => "Gear";
                public override int Count => 2;
            }
            """).Make("Game.Gear");

        model.ModelType.Properties.Select(property => property.Name).Should().Equal("Note", "Count", "Title", "Close");
        Read(model, "Note").Object.Should().Be("Gear");
        Read(model, "Title").Object.Should().Be("Page");
    }

    [Fact]
    public void AClassInTwoFilesAndOneOutsideAnyNamespaceAreWrittenOnce()
    {
        ViewModel model = _project.WithCode("""
            public sealed partial class Gear : ViewModel, IDisposable { public int Count => 2; }
            public sealed partial class Gear : IDisposable { public void Dispose() { } }
            """).Make("Gear");

        Read(model, "Count").Number.Should().Be(2);
    }

    [Theory]
    [InlineData("public sealed class Gear : ViewModel { }", "SLV001", "partial class")]
    [InlineData("public static class Outer { public sealed partial class Gear : ViewModel { } }", "SLV002", "inside another")]
    [InlineData("public sealed partial class Gear<T> : ViewModel { }", "SLV002", "generic")]
    public void AClassTheBuildCannotAddToIsTold(string code, string id, string words)
    {
        (_, string[] problems) = _project.WithCode(code).Generate();

        problems.Should().Contain(problem => problem.Contains(id) && problem.Contains(words));
    }

    private delegate void Change(ref ViewValue value);

    private static ViewValue Read(ViewModel model, string name)
    {
        ViewValue value = default;
        model.ModelType.Read(model, model.ModelType.Find(name), ref value);
        return value;
    }

    private static ViewValue Write(ViewModel model, string name, Change change)
    {
        ViewValue value = default;
        change(ref value);
        model.ModelType.Write(model, model.ModelType.Find(name), value);
        return Read(model, name);
    }
}
