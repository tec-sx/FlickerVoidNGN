using System.Text;

using Straylight.Editor.Core.Undo;

namespace Straylight.Editor.Assets.Tests;

public sealed class UnsavedContentUndoTests : IDisposable
{
    private const string Saved = """{ "parameters": { "specular": 0.5 } }""";
    private const string First = """{ "parameters": { "specular": 1 } }""";
    private const string Second = """{ "parameters": { "specular": 2 } }""";

    private readonly UnsavedContentTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Theory]
    [InlineData("write")]
    [InlineData("move")]
    [InlineData("delete")]
    public void FailedOperationKeepsEditsAndUndo(string operation)
    {
        IContentManager disk = Substitute.For<IContentManager>();
        string path = "Brick.slmat";
        string fullPath = Path.Combine(_builder.Folder, path);
        disk.GetFullPath(path).Returns(fullPath);
        disk.GetFullPath("New.slmat").Returns(Path.Combine(_builder.Folder, "New.slmat"));
        disk.WhenForAnyArgs(Execute).Do(Fail);
        UnsavedContent content = new UnsavedContent(disk);
        byte[] edited = Encoding.UTF8.GetBytes(First);
        content.Edit(path, edited);
        UndoHistory history = content.GetHistory(path);
        Action change = Apply;

        change.Should().Throw<IOException>();

        content.Read(path).Should().Equal(edited);
        history.Undo().Should().BeTrue();
        content.HasUnsaved.Should().BeFalse();

        void Apply()
        {
            Execute(content);
        }

        void Execute(IContentManager manager)
        {
            if (operation == "write")
            {
                manager.Write(path, Array.Empty<byte>());
            }
            else if (operation == "move")
            {
                manager.Move(path, "New.slmat");
            }
            else
            {
                manager.Delete(path);
            }
        }

        void Fail(NSubstitute.Core.CallInfo call)
        {
            throw new IOException("Blocked.");
        }
    }

    [Fact]
    public void FolderDeleteHonoursPathCaseAndDirectoryBoundaries()
    {
        UnsavedContent edits = _builder.Build();
        byte[] changed = Encoding.UTF8.GetBytes(First);
        edits.Edit("art/Brick.slmat", changed);
        edits.Edit("Artwork/Brick.slmat", changed);

        edits.Delete("Art");

        edits.IsUnsaved("art/Brick.slmat").Should().Be(!OperatingSystem.IsWindows());
        edits.IsUnsaved("Artwork/Brick.slmat").Should().BeTrue();
    }

    [Fact]
    public void UndoesAnEditBackToTheFileOnDiskAndRedoesIt()
    {
        UnsavedContent content = _builder.WithFile("Brick.slmat", Saved).Build();
        List<string> restored = [];
        content.Restored += restored.Add;
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));
        UndoHistory history = content.GetHistory("Brick.slmat");

        history.Undo();

        content.IsUnsaved("Brick.slmat").Should().BeFalse();
        Read(content).Should().Be(Saved);
        restored.Should().ContainSingle();
        history.Redo();
        content.IsUnsaved("Brick.slmat").Should().BeTrue();
        Read(content).Should().Be(First);
    }

    [Fact]
    public void AnEditKeepsTheCommentsAndLayoutOfTheFileThroughUndoAndSave()
    {
        const string commented = "// Rough brick.\n{ \"parameters\": {\n    \"specular\": 0.50, // wet\n} }\n";
        string edited = commented.Replace("0.50", "2");
        UnsavedContent content = _builder.WithFile("Brick.slmat", commented).Build();
        UndoHistory history = content.GetHistory("Brick.slmat");

        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(Second));

        Read(content).Should().Be(edited);
        history.Undo();
        history.Undo();
        content.HasUnsaved.Should().BeFalse();
        history.Redo();
        history.Redo();
        content.SaveAll();
        _builder.ReadFile("Brick.slmat").Should().Be(edited);
        history.Undo();
        history.Undo();
        Read(content).Should().Be(commented);
    }

    [Fact]
    public void ContentsKeptForAnotherHistoryHaveTheFilesCommentsAndLeaveNothingUnsavedWhenTheyAreTheSame()
    {
        const string commented = "{ \"parameters\": { \"specular\": 0.50 /* wet */ } }";
        UnsavedContent content = _builder.WithFile("Brick.slmat", commented).Build();

        content.Keep("Brick.slmat", Encoding.UTF8.GetBytes(First));

        Read(content).Should().Be(commented.Replace("0.50", "1"));
        content.Keep("Brick.slmat", Encoding.UTF8.GetBytes(Saved));
        content.HasUnsaved.Should().BeFalse();
    }

    [Fact]
    public void KeepsBytesThatAreNoTextAsTheyAre()
    {
        byte[] tile = [(byte)'S', (byte)'L', (byte)'T', (byte)'T', 0, 1, 255];
        UnsavedContent content = _builder.WithFile("Hill.sltile", "SLTT").Build();

        content.Keep("Hill.sltile", tile);

        content.Read("Hill.sltile").Should().Equal(tile);
    }

    [Fact]
    public void UndoesEditsOneAtATime()
    {
        UnsavedContent content = _builder.WithFile("Brick.slmat", Saved).Build();
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(Second));

        content.GetHistory("Brick.slmat").Undo();

        Read(content).Should().Be(First);
        content.IsUnsaved("Brick.slmat").Should().BeTrue();
    }

    [Fact]
    public void KeepsTheHistoryThroughASaveAndUndoesPastIt()
    {
        UnsavedContent content = _builder.WithFile("Brick.slmat", Saved).Build();
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));
        content.Save("Brick.slmat");

        content.GetHistory("Brick.slmat").Undo();

        content.IsUnsaved("Brick.slmat").Should().BeTrue();
        Read(content).Should().Be(Saved);
    }

    [Fact]
    public void ForgetsTheHistoryWhenTheEditsAreDiscarded()
    {
        UnsavedContent content = _builder.WithFile("Brick.slmat", Saved).Build();
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));

        content.Discard("Brick.slmat");

        content.GetHistory("Brick.slmat").CanUndo.Should().BeFalse();
    }

    [Fact]
    public void ForgetsTheHistoryWhenTheFileChangesOnDisk()
    {
        UnsavedContent content = _builder.WithFile("Brick.slmat", Saved).Build();
        content.Edit("Brick.slmat", Encoding.UTF8.GetBytes(First));
        content.Save("Brick.slmat");

        _builder.ChangeOnDisk("Brick.slmat", Second);

        content.GetHistory("Brick.slmat").CanUndo.Should().BeFalse();
    }

    private static string Read(UnsavedContent content)
    {
        byte[] bytes = content.Read("Brick.slmat");
        return Encoding.UTF8.GetString(bytes);
    }
}
