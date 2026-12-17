using System;
using System.Reflection;
using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Layers;
using Straylight.Framework.Interface.UI.Views;

namespace Straylight.Framework.Interface.UI.Tests.Views;

/// <summary>Views come by path from the sources added, bound to their view models, with the theme's resources, and are made again as their files are saved.</summary>
public sealed class ViewLibraryTests
{
    [Fact]
    public void AViewIsLoadedByItsPathAndBoundToItsViewModel()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();
        TitledModel model = new TitledModel();

        View view = views.Load("Views/Label.xaml", model);
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        view.Path.Should().Be("Views/Label.xaml");
        view.ViewModel.Should().BeSameAs(model);
        UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Text.Should().Be("The cellar key");
    }

    [Fact]
    public void AViewFollowsItsViewModelAsItChanges()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();
        TitledModel model = new TitledModel();
        View view = views.Load("Views/Label.xaml", model);
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        model.Title = "The bell";
        builder.Game.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Text.Should().Be("The bell");
    }

    [Fact]
    public void ABindingToAMissingPropertyIsLogged()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        builder.Game.ExpectingProblems();
        ViewLibrary views = builder.Build();

        View view = views.Load("Views/Label.xaml", new EmptyModel());
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        builder.Game.Warnings().Should().Contain("Title");
    }

    [Fact]
    public void TheThemesResourcesReachEveryView()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();

        views.SetTheme("Themes/Theme.xaml");
        View view = views.Load("Views/Inked.xaml", new EmptyModel());
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        views.Theme.Should().Be("Themes/Theme.xaml");
        Noesis.SolidColorBrush ink = (Noesis.SolidColorBrush)UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Foreground;
        ink.Color.G.Should().Be(0x20);
    }

    [Fact]
    public void ResourcesAddedOverTheThemeReachEveryViewAndStayOverANewTheme()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();

        views.AddResources("Themes/More.xaml");
        views.SetTheme("Themes/Theme.xaml");
        views.SetTheme("Themes/Theme.xaml");
        string xaml = "<Grid xmlns=\"http://schemas.microsoft.com/winfx/2006/xaml/presentation\" xmlns:x=\"http://schemas.microsoft.com/winfx/2006/xaml\">"
            + "<TextBlock x:Name=\"Text\" Text=\"Paper\" Foreground=\"{StaticResource Paper}\" /></Grid>";
        View view = views.Parse(xaml, new EmptyModel());
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        Noesis.SolidColorBrush paper = (Noesis.SolidColorBrush)UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Foreground;
        paper.Color.G.Should().Be(0x50);
    }

    [Fact]
    public void PicturesAndFontsComeFromTheSources()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();

        View view = views.Load("Views/Shapes.xaml", new EmptyModel());
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        Noesis.Image picture = UIManagerTestsBuilder.Find<Noesis.Image>(view, "Picture");
        picture.DesiredSize.Width.Should().Be(2);
        picture.DesiredSize.Height.Should().Be(2);
    }

    [Fact]
    public void AFileInTheSourceFolderIsReadInPlaceOfTheAssemblysCopy()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();
        builder.WriteSource("Views/Label.xaml", ViewLibraryTestsBuilder.Label("From the folder"));
        builder.UseSourceFolder();

        View view = views.Load("Views/Label.xaml", new EmptyModel());

        UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Text.Should().Be("From the folder");
    }

    [Fact]
    public void AViewIsMadeAgainInPlaceAsItsFileIsSavedKeepingItsViewModel()
    {
        using ViewLibraryTestsBuilder builder = new ViewLibraryTestsBuilder();
        ViewLibrary views = builder.Build();
        builder.WriteSource("Views/Saved.xaml", ViewLibraryTestsBuilder.Label("Before"));
        builder.UseSourceFolder();
        TitledModel model = new TitledModel();
        View view = views.Load("Views/Saved.xaml", model);
        builder.Game.UI.Layers.Add(view, 0);
        builder.Game.Frame();

        builder.WriteSource("Views/Saved.xaml", ViewLibraryTestsBuilder.Label("After"));
        string text = builder.FramesUntilChanged(view, TimeSpan.FromSeconds(3));

        text.Should().Be("After");
        view.Root.DataContext.Should().BeSameAs(model);
        views.Loaded.Should().Be(1);
    }

    [Fact]
    public void TheSourceFolderIsTheOneTheAssemblysMetadataNames()
    {
        string written = "/tmp/Game/Source/Interface";
        Assembly assembly = ViewLibraryTestsBuilder.AssemblyNaming(written);

        string? folder = ViewLibrary.FindSourceFolder(assembly);
        string? none = ViewLibrary.FindSourceFolder(typeof(ViewLibraryTests).Assembly);

        folder.Should().Be(written);
        none.Should().BeNull();
    }

    [Fact]
    public void AnInterfaceGoneTakesItsSourcesWithIt()
    {
        string path;
        using (ViewLibraryTestsBuilder first = new ViewLibraryTestsBuilder())
        {
            ViewLibrary views = first.Build();
            first.WriteSource("Views/Label.xaml", ViewLibraryTestsBuilder.Label("From the folder"));
            first.UseSourceFolder();
            path = "Views/Label.xaml";
        }

        using ViewLibraryTestsBuilder second = new ViewLibraryTestsBuilder();
        ViewLibrary next = second.Build();
        View view = next.Load(path, new TitledModel());
        second.Game.UI.Layers.Add(view, LayerStack.HudOrder);
        second.Game.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Text.Should().Be("The cellar key");
    }

    [Fact]
    public void AnInterfaceGoneLeavesTheSourcesANewerOneAddedToo()
    {
        ViewLibraryTestsBuilder first = new ViewLibraryTestsBuilder();
        first.Build();
        using ViewLibraryTestsBuilder second = new ViewLibraryTestsBuilder();
        ViewLibrary next = second.Build();
        first.Dispose();

        View view = next.Load("Views/Label.xaml", new TitledModel());
        second.Game.UI.Layers.Add(view, LayerStack.HudOrder);
        second.Game.Frame();

        UIManagerTestsBuilder.Find<Noesis.TextBlock>(view, "Text").Text.Should().Be("The cellar key");
    }
}
