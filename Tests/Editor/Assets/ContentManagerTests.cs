using System;
using System.IO;
using System.Text;

namespace Straylight.Editor.Assets.Tests;

public sealed class ContentManagerTests : IDisposable
{
    private readonly ContentManagerTestsBuilder _builder = new ContentManagerTestsBuilder();

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SaveAllKeepsFailedEditsAndHistoryForRetry(bool failSource)
    {
        ContentManager disk = _builder.Build();
        UnsavedContent content = new UnsavedContent(disk);
        byte[] before = Encoding.UTF8.GetBytes("before");
        byte[] edited = Encoding.UTF8.GetBytes("edited");
        disk.Write("Brick.slmat", before);
        content.Edit("A.slmat", edited);
        content.Edit("Brick.slmat", edited);
        List<string> conflicts = new List<string>();
        content.ChangedOnDisk += conflicts.Add;
        string folder = failSource ? _builder.Source : _builder.Built;
        string blocked = Path.Combine(folder, "Brick.slmat.tmp");
        Directory.CreateDirectory(blocked);

        Action save = content.SaveAll;
        save.Should().Throw<IOException>().WithMessage("*Brick.slmat*");

        conflicts.Should().BeEmpty();
        content.UnsavedPaths.Should().Equal("Brick.slmat");
        content.Read("Brick.slmat").Should().Equal(edited);
        string source = Path.Combine(_builder.Source, "Brick.slmat");
        string built = Path.Combine(_builder.Built, "Brick.slmat");
        File.ReadAllBytes(source).Should().Equal(failSource ? before : edited);
        File.ReadAllBytes(built).Should().Equal(before);
        disk.NotifyChanged("Brick.slmat");
        conflicts.Should().ContainSingle();
        Directory.Delete(blocked);
        content.SaveAll();

        content.HasUnsaved.Should().BeFalse();
        conflicts.Should().ContainSingle();
        File.ReadAllBytes(source).Should().Equal(edited);
        File.ReadAllBytes(built).Should().Equal(edited);
        content.GetHistory("Brick.slmat").Undo().Should().BeTrue();
        content.Read("Brick.slmat").Should().Equal(before);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void WritesAGameFileToTheSourceContentAsWellAsTheBuilt()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");

        content.Write("Materials/Brick.slmat", material);

        File.Exists(Path.Combine(_builder.Source, "Materials", "Brick.slmat")).Should().BeTrue("the copied content is lost when the game builds again");
        File.Exists(Path.Combine(_builder.Built, "Materials", "Brick.slmat")).Should().BeTrue();
    }

    [Fact]
    public void WritesAFileOfADeeperSourceFolderThere()
    {
        ContentManager content = _builder.Build();
        byte[] tags = Encoding.UTF8.GetBytes("{ \"tags\": [] }");

        content.Write("Config/Hollow.sltags", tags);

        File.Exists(Path.Combine(_builder.Config, "Hollow.sltags")).Should().BeTrue();
        Directory.Exists(Path.Combine(_builder.Source, "Config")).Should().BeFalse("the content's own folder is built around the others");
    }

    [Fact]
    public void WritesAFileOfACopiedKitIntoTheKitsOwnContent()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");

        content.Write("Kits/Handling/Aim.slmat", material);

        File.Exists(Path.Combine(_builder.Module, "Aim.slmat")).Should().BeTrue();
        Directory.Exists(Path.Combine(_builder.Source, "Kits")).Should().BeFalse();
    }

    [Theory]
    [InlineData("Scenes/Yard.slscene", true)]
    [InlineData("Config/Hollow.sltags", true)]
    [InlineData("Kits/Handling/Aim.slmat", true)]
    [InlineData("Kits/Map/Pin.slmat", false)]
    [InlineData("Extensions/Props/Crate.slprop", false)]
    [InlineData("Engine/Rendering/Materials/Brass.slmat", false)]
    public void KnowsTheProjectsFilesFromTheEnginesByWhereTheyAreBuiltFrom(string path, bool project)
    {
        UnsavedContent content = new UnsavedContent(_builder.Build());

        content.IsProjectFile(path).Should().Be(project);
    }

    [Fact]
    public void LeavesTheEnginesFilesOutOfTheSourceContent()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");

        content.Write("Engine/Rendering/Materials/Brass.slmat", material);

        Directory.Exists(Path.Combine(_builder.Source, "Engine")).Should().BeFalse();
    }

    [Fact]
    public void DeletesAGameFileFromTheSourceContentToo()
    {
        ContentManager content = _builder.Build();
        byte[] material = Encoding.UTF8.GetBytes("{ \"parameters\": {} }");
        content.Write("Brick.slmat", material);

        content.Delete("Brick.slmat");

        File.Exists(Path.Combine(_builder.Source, "Brick.slmat")).Should().BeFalse();
    }
}
