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
