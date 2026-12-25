using System.Text;

using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public sealed class FolderSourceTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "straylight-files-" + Guid.NewGuid().ToString("N"));

    public FolderSourceTests()
    {
        Directory.CreateDirectory(Path.Combine(_root, "Moods"));
        File.WriteAllText(Path.Combine(_root, "Moods", "Dusk.slmood"), "{}");
    }

    [Fact]
    public void ReadsAndListsFilesByPathsWithForwardSlashes()
    {
        using FolderSource source = new FolderSource(_root, false);

        bool exists = source.Exists("Moods/Dusk.slmood");
        List<string> listed = new List<string>();
        source.List("Moods", "*", listed);

        exists.Should().BeTrue();
        listed.Should().Equal("Moods/Dusk.slmood");
        source.GetFullPath("Moods/Dusk.slmood").Should().Be(Path.Combine(_root, "Moods", "Dusk.slmood"));
    }

    [Fact]
    public void WritesIntoFoldersNotThereYet()
    {
        using FolderSource source = new FolderSource(_root, false);

        Write(source, "Saves/Quick/Save.json", "{}");

        File.Exists(Path.Combine(_root, "Saves", "Quick", "Save.json")).Should().BeTrue();
    }

    [Fact]
    public void TellsOfAFileSavedOnDiskOnceItsWritesSettle()
    {
        using FolderSource source = new FolderSource(_root, true);
        List<string> changed = new List<string>();

        File.WriteAllText(Path.Combine(_root, "Moods", "Dusk.slmood"), """{ "name": "Dusk" }""");
        DateTime until = DateTime.UtcNow.AddSeconds(5);
        while (changed.Count == 0 && DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
            source.CollectChanges(changed);
        }

        changed.Should().Equal("Moods/Dusk.slmood");
    }

    [Fact]
    public void DoesNotTellOfFilesItWroteItself()
    {
        using FolderSource source = new FolderSource(_root, true);
        List<string> changed = new List<string>();

        Write(source, "Moods/Noon.slmood", "{}");
        Write(source, "Moods/Dusk.slmood", "{ \"written\": \"over the old file\" }");

        File.WriteAllText(Path.Combine(_root, "Moods", "Dawn.slmood"), "{ }");
        DateTime until = DateTime.UtcNow.AddSeconds(1);
        while (DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
            source.CollectChanges(changed);
        }

        changed.Should().Equal(new string[] { "Moods/Dawn.slmood" }, "neither its own files nor the files it wrote them through are told");
    }

    [Fact]
    public void TheFileIsTheOldOneUntilTheWriteIsClosedWhole()
    {
        using FolderSource source = new FolderSource(_root, false);
        string full = Path.Combine(_root, "Moods", "Dusk.slmood");
        byte[] bytes = Encoding.UTF8.GetBytes("""{ "name": "Dusk" }""");

        Stream file = source.OpenWrite("Moods/Dusk.slmood");
        file.Write(bytes);
        file.Flush();
        string during = File.ReadAllText(full);
        source.CloseWrite(file, true);
        string after = File.ReadAllText(full);

        during.Should().Be("{}", "what is written lies beside the file until it is whole");
        after.Should().Be("""{ "name": "Dusk" }""");
        Directory.GetFiles(Path.Combine(_root, "Moods")).Should().Equal(full);
    }

    [Fact]
    public void KeepsTheOldFileWhenAWriteIsNotWhole()
    {
        using FolderSource source = new FolderSource(_root, false);
        string full = Path.Combine(_root, "Moods", "Dusk.slmood");

        Stream file = source.OpenWrite("Moods/Dusk.slmood");
        file.Write(Encoding.UTF8.GetBytes("""{ "name": "Du"""));
        source.CloseWrite(file, false);

        File.ReadAllText(full).Should().Be("{}");
        Directory.GetFiles(Path.Combine(_root, "Moods")).Should().Equal(new string[] { full }, "the file written beside it is gone");
    }

    [Fact]
    public void KeepsTheOldFileWhenTheStreamIsOnlyClosed()
    {
        using FolderSource source = new FolderSource(_root, false);
        string full = Path.Combine(_root, "Moods", "Dusk.slmood");

        using (Stream file = source.OpenWrite("Moods/Dusk.slmood"))
        {
            file.Write(Encoding.UTF8.GetBytes("""{ "name": "Du"""));
        }

        File.ReadAllText(full).Should().Be("{}", "only CloseWrite says the file is whole");
        Directory.GetFiles(Path.Combine(_root, "Moods")).Should().Equal(full);
    }

    [Fact]
    public void WritesOverAFileLeftBesideByARunThatEnded()
    {
        using FolderSource source = new FolderSource(_root, false);
        string full = Path.Combine(_root, "Moods", "Dusk.slmood");
        File.WriteAllText(SafeFile.GetTempPath(full), "half of an old save");

        Write(source, "Moods/Dusk.slmood", "whole");

        File.ReadAllText(full).Should().Be("whole");
        Directory.GetFiles(Path.Combine(_root, "Moods")).Should().Equal(full);
    }

    [Fact]
    public void ClosesOnlyAWriteItOpened()
    {
        using FolderSource source = new FolderSource(_root, false);
        using MemoryStream other = new MemoryStream();

        Action close = () => source.CloseWrite(other, true);

        close.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void TellsOfTheFilesWrittenWhileTheWatcherLostChanges()
    {
        using FolderSource source = new FolderSource(_root, true);
        List<string> changed = new List<string>();
        File.SetLastWriteTimeUtc(Path.Combine(_root, "Moods", "Dusk.slmood"), DateTime.UtcNow.AddHours(-1));
        source.CollectChanges(changed);

        // The watcher's buffer overflows in a burst of writes and it hears of none of them: here one file, and the watcher told so.
        File.WriteAllText(Path.Combine(_root, "Moods", "Noon.slmood"), "{ }");
        Thread.Sleep(300);
        source.CollectChanges(changed);
        changed.Clear();
        source.LoseChanges();
        DateTime until = DateTime.UtcNow.AddSeconds(5);
        while (changed.Count == 0 && DateTime.UtcNow < until)
        {
            Thread.Sleep(50);
            source.CollectChanges(changed);
        }

        changed.Should().Equal(new string[] { "Moods/Noon.slmood" }, "every file written since about the last collection is told again, older ones are not");
        source.TakeLostChanges().Should().Be(1);
        source.TakeLostChanges().Should().Be(0);
    }

    private static void Write(FolderSource source, string path, string text)
    {
        Stream file = source.OpenWrite(path);
        byte[] bytes = Encoding.UTF8.GetBytes(text);
        file.Write(bytes);
        source.CloseWrite(file, true);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }
}
