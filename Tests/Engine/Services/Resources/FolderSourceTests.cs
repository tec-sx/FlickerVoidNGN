using System.Text;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public sealed class FolderSourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "straylight-files-" + Guid.NewGuid().ToString("N"));

    public FolderSourceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Moods"));
        File.WriteAllText(Path.Combine(_root, "Moods", "Dusk.fvmood"), "{}");
    }

    [Fact]
    public void ReadsAndListsFilesByPathsWithForwardSlashes()
    {
        using FolderSource source = new FolderSource(_root, false);

        bool exists = source.Exists("Moods/Dusk.fvmood");
        List<string> listed = new List<string>();
        source.List("Moods", "*", listed);

        exists.Should().BeTrue();
        listed.Should().Equal("Moods/Dusk.fvmood");
        source.GetFullPath("Moods/Dusk.fvmood").Should().Be(Path.Combine(_root, "Moods", "Dusk.fvmood"));
    }

    [Fact]
    public void WritesIntoFoldersNotThereYet()
    {
        using FolderSource source = new FolderSource(_root, false);

        using (Stream file = source.OpenWrite("Saves/Quick/Save.json"))
        {
            byte[] bytes = Encoding.UTF8.GetBytes("{}");
            file.Write(bytes);
        }

        File.Exists(Path.Combine(_root, "Saves", "Quick", "Save.json")).Should().BeTrue();
    }

    [Fact]
    public void TellsOfAFileSavedOnDiskOnceItsWritesSettle()
    {
        using FolderSource source = new FolderSource(_root, true);
        List<string> changed = new List<string>();

        File.WriteAllText(Path.Combine(_root, "Moods", "Dusk.fvmood"), """{ "name": "Dusk" }""");
        DateTime until = DateTime.UtcNow.AddSeconds(5);
        while (changed.Count == 0 && DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
            source.CollectChanges(changed);
        }

        changed.Should().Equal("Moods/Dusk.fvmood");
    }

    [Fact]
    public void DoesNotTellOfFilesItWroteItself()
    {
        using FolderSource source = new FolderSource(_root, true);
        List<string> changed = new List<string>();

        using (Stream file = source.OpenWrite("Moods/Noon.fvmood"))
        {
            byte[] bytes = Encoding.UTF8.GetBytes("{}");
            file.Write(bytes);
        }

        File.WriteAllText(Path.Combine(_root, "Moods", "Dusk.fvmood"), "{ }");
        DateTime until = DateTime.UtcNow.AddSeconds(1);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
            source.CollectChanges(changed);
        }

        changed.Should().Equal("Moods/Dusk.fvmood");
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
