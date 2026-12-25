using Straylight.Editor.Assets.Tags;
using Straylight.Editor.Core.Tags;

namespace Straylight.Editor.Assets.Tests.Tags;

public sealed class ProjectTagsTests : IDisposable
{
    private readonly ProjectTagsTestsBuilder _builder = new();

    [Fact]
    public void FillsTheCatalogWithTheDeclaredTagsAndTheTagsInUseWithTheirCounts()
    {
        _builder.WithFile(ProjectTagsTestsBuilder.TagsFile, """{ "tags": ["Ambience.Rain"] }""");

        _builder.Build();

        _builder.Catalog.Names.Should().Equal("Ambience", "Ambience.Rain", "Character", "Character.Fox", "Music", "Music.Drums", "Music.Drums.Cellar");
        _builder.Catalog.UsesOf("Music.Drums").Should().Be(1, "the engine's own content is not the project's");
        _builder.Catalog.UsesBelow("Music").Should().Be(2);
    }

    [Fact]
    public void KeepsATagAddedInThePickerInTheProjectsTagsFile()
    {
        _builder.Build();

        _builder.Catalog.Add("Music.Chase");

        _builder.ReadFile(ProjectTagsTestsBuilder.TagsFile).Should().Contain("\"Music.Chase\"");
    }

    [Fact]
    public void KeepsTheCommentsOfTheTagsFileAndOfTheFilesItRenamesTagsIn()
    {
        const string declared = "{\n  // What the street plays.\n  \"tags\": [\"Character\", \"Character.Fox\", \"Music\", \"Music.Drums\", \"Music.Drums.Cellar\", \"Weather\"]\n}\n";
        const string scene = "{ \"entities\": [\n  // The inn.\n  { \"id\": \"0000000000000001\", \"trigger\": { \"requiredTags\": [\"Music.Drums\"] } }\n] }\n";
        _builder.WithFile(ProjectTagsTestsBuilder.TagsFile, declared).WithFile("Main.slscene", scene);

        _builder.Build();

        _builder.Catalog.Names.Should().Contain("Weather", "a file with comments is read");
        _builder.ReadFile(ProjectTagsTestsBuilder.TagsFile).Should().Contain("// What the street plays.");
        _builder.Catalog.Rename("Music.Drums", "Music.Beats", out string? why).Should().BeTrue(why);
        _builder.ReadFile("Main.slscene").Should().Be(scene.Replace("Drums", "Beats"));
        _builder.ReadFile(ProjectTagsTestsBuilder.TagsFile).Should().Contain("// What the street plays.").And.Contain("\"Music.Beats\"");
    }

    [Fact]
    public void RenamesATagInEveryFileThatUsesItAndSaysWhichFilesChanged()
    {
        _builder.Build();

        _builder.Catalog.Rename("Music.Drums", "Music.Beats", out string? why).Should().BeTrue(why);

        string scene = _builder.ReadFile("Main.slscene");
        scene.Should().Contain("\"Music.Beats\"").And.Contain("\"Music.Beats.Cellar\"").And.NotContain("Music.Drums");
        _builder.Rewritten.Should().Equal("Main.slscene");
        _builder.ReadFile("Engine/Skip.slscene").Should().Contain("Music.Drums");
    }

    [Fact]
    public void RenamesATagInTheFilesOfACopiedKitToo()
    {
        _builder.WithFile("Kits/Handling/Cellar.slscene", ProjectTagsTestsBuilder.Scene);
        _builder.Build();

        _builder.Catalog.Rename("Music.Drums", "Music.Beats", out string? why).Should().BeTrue(why);

        _builder.Rewritten.Should().Equal("Kits/Handling/Cellar.slscene", "Main.slscene");
    }

    [Fact]
    public void RenamesADefinitionsIdWithEverythingThatNamesIt()
    {
        _builder.WithFile("Data/Strength.sldata", """{ "type": "attribute", "id": "Body.Strength", "name": { "key": "Body.Strength.Name", "text": "Strength" } }""");
        _builder.WithFile("Data/Lift.sldata", """{ "type": "check", "id": "Check.Lift", "attribute": "Body.Strength", "stage": "Body" }""");
        _builder.Build();

        _builder.Catalog.Rename("Body.Strength", "Body.Might", out string? why).Should().BeTrue(why);

        _builder.ReadFile("Data/Strength.sldata").Should().Contain("\"id\": \"Body.Might\"").And.Contain("Body.Strength.Name", "a text's key is no tag");
        _builder.ReadFile("Data/Lift.sldata").Should().Contain("\"attribute\": \"Body.Might\"");
    }

    [Fact]
    public void TellsWhereATagIsUsedInTheProjectsFiles()
    {
        _builder.WithFile("Data/Strength.sldata", """{ "type": "attribute", "id": "Body.Strength" }""");
        _builder.WithFile("Data/Lift.sldata", """{ "type": "check", "id": "Check.Lift", "attribute": "Body.Strength", "stage": "Body" }""");
        ProjectTags tags = _builder.Build();

        IReadOnlyList<TagUse> uses = tags.FindUses("Body");
        IReadOnlyList<TagUse> triggers = tags.FindUses("Music.Drums.Cellar");

        uses.Select(use => use.Path + ": " + use.Where).Should().Equal("Data/Lift.sldata: attribute", "Data/Strength.sldata: its id");
        triggers.Select(use => use.Path + ": " + use.Where).Should().Equal("Main.slscene: Cellar › trigger › requiredTags › [0]");
    }

    [Fact]
    public void KeepsATagThatADefinitionIsNamedBy()
    {
        _builder.WithFile("Data/Strength.sldata", """{ "type": "attribute", "id": "Body.Strength" }""");
        _builder.Build();

        _builder.Catalog.Remove("Body", out string? why).Should().BeFalse();

        why.Should().Be("Body.Strength is what Data/Strength.sldata is named by: delete that file first.");
        _builder.ReadFile("Data/Strength.sldata").Should().Contain("Body.Strength");
    }

    [Fact]
    public void RemovesATagFromEveryFile()
    {
        _builder.Build();

        _builder.Catalog.Remove("Music", out string? why).Should().BeTrue(why);

        _builder.ReadFile("Main.slscene").Should().NotContain("Music").And.Contain("Character.Fox");
    }

    [Fact]
    public void RefusesToRewriteFilesWhileThereIsUnsavedWork()
    {
        _builder.Busy("Save your work first: renaming a tag rewrites the files that use it.");
        _builder.Build();

        _builder.Catalog.Rename("Music.Drums", "Music.Beats", out string? why).Should().BeFalse();

        why.Should().StartWith("Save your work first");
        _builder.ReadFile("Main.slscene").Should().Contain("Music.Drums");
        _builder.Catalog.Contains("Music.Drums").Should().BeTrue();
    }

    public void Dispose() => _builder.Dispose();
}
