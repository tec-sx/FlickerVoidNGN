using System.Text;

using Straylight.Engine.Services.Memory;
using Straylight.Engine.Services.Resources;

namespace Straylight.Engine.Services.Tests.Resources;

public sealed class ResourceManagerTests : IDisposable
{
    private readonly ResourceManagerTestsBuilder _builder = new ResourceManagerTestsBuilder();

    [Fact]
    public void ReadsAFileOnceAndGivesTheSameObjectAfter()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Moods/Dusk.fvmood", """{ "name": "Dusk", "exposure": 0.5 }""");
        ResourceManager resources = _builder.WithSource(files).Build();

        Mood first = resources.Load<Mood>("Moods/Dusk.fvmood");
        Mood second = resources.Load<Mood>("moods/../Moods/Dusk.fvmood".Replace("moods/../", ""));

        first.Name.Should().Be("Dusk");
        first.Exposure.Should().Be(0.5f);
        second.Should().BeSameAs(first);
    }

    [Fact]
    public void ReadsAKindWithItsOwnersLoader()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();

        Shout shout = resources.Load<Shout>("Hello.shout");
        resources.Load<Shout>("Hello.shout");

        shout.Text.Should().Be("HELLO");
        _builder.Shouts.Loads.Should().Be(1);
    }

    [Fact]
    public void ALaterSourceWinsOverAnEarlierOne()
    {
        MemoryFileSource engine = new MemoryFileSource("Engine");
        engine.Add("Moods/Dusk.fvmood", """{ "name": "Engine's" }""");
        engine.Add("Moods/Noon.fvmood", """{ "name": "Noon" }""");
        MemoryFileSource game = new MemoryFileSource("Game");
        game.Add("Moods/Dusk.fvmood", """{ "name": "Game's" }""");
        ResourceManager resources = _builder.WithSource(engine).WithSource(game).Build();

        Mood dusk = resources.Load<Mood>("Moods/Dusk.fvmood");
        Mood noon = resources.Load<Mood>("Moods/Noon.fvmood");

        dusk.Name.Should().Be("Game's");
        noon.Name.Should().Be("Noon");
    }

    [Fact]
    public void AMissingOrBrokenFileThrowsWithItsPath()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Broken.fvmood", "{ not json");
        ResourceManager resources = _builder.WithSource(files).Build();

        Action missing = () => resources.Load<Mood>("Missing.fvmood");
        Action broken = () => resources.Load<Mood>("Broken.fvmood");
        bool loaded = resources.TryLoad("Broken.fvmood", out Mood? mood, out string? problem);

        missing.Should().Throw<ResourceException>().Which.Path.Should().Be("Missing.fvmood");
        broken.Should().Throw<ResourceException>().Which.Path.Should().Be("Broken.fvmood");
        loaded.Should().BeFalse();
        mood.Should().BeNull();
        problem.Should().StartWith("Broken.fvmood:");
    }

    [Fact]
    public void AFileOfAnUnknownKindOrAnotherTypeThrows()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Notes.txt", "hello");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();

        Action unknown = () => resources.Load<Shout>("Notes.txt");
        Action wrongType = () => resources.Load<Mood>("Hello.shout");

        unknown.Should().Throw<ResourceException>().WithMessage("*no kind of file*");
        wrongType.Should().Throw<ResourceException>().WithMessage("*Shout*");
    }

    [Fact]
    public void RefusesPathsThatLeadOutside()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        ResourceManager resources = _builder.WithSource(files).Build();

        Action outside = () => resources.Exists("../Secrets.txt");

        outside.Should().Throw<ArgumentException>();
    }

    [Fact]
    public void ReadsALargeFileIntoMemoryTheCollectorNeverSees()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        byte[] bytes = new byte[5000];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)index;
        }

        files.Add("Sounds/Rain.ogg", bytes);
        ResourceManager resources = _builder.WithSource(files).Build();

        NativeBuffer<byte> buffer = resources.ReadNative("Sounds/Rain.ogg", MemoryTagType.Sound);
        MemoryStatistics statistics = new MemoryStatistics();
        _builder.Memory.GetStatistics(ref statistics);

        buffer.AsSpan().SequenceEqual(bytes).Should().BeTrue();
        statistics.GetNativeBytes(MemoryTagType.Sound).Should().Be(5000);
        _builder.Memory.Free(ref buffer);
    }

    [Fact]
    public void ReadsTheRestOfAnOpenedFileIntoNativeMemory()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        byte[] bytes = new byte[100];
        for (int index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)index;
        }

        files.Add("Models/Crate.fvmodel", bytes);
        ResourceManager resources = _builder.WithSource(files).Build();
        Stream file = resources.Open("Models/Crate.fvmodel");
        file.Position = 10;

        NativeBuffer<byte> buffer = resources.ReadNative(file, "Models/Crate.fvmodel", MemoryTagType.Meshes);
        file.Dispose();
        MemoryStatistics statistics = new MemoryStatistics();
        _builder.Memory.GetStatistics(ref statistics);

        buffer.Length.Should().Be(90);
        buffer.AsSpan()[0].Should().Be(10);
        statistics.GetNativeBytes(MemoryTagType.Meshes).Should().Be(90);
        _builder.Memory.Free(ref buffer);
    }

    [Fact]
    public void UnloadingDisposesWhatItKeptSoTheNextLoadReadsAgain()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        Shout first = resources.Load<Shout>("Hello.shout");

        bool unloaded = resources.Unload("Hello.shout");
        bool again = resources.Unload("Hello.shout");
        Shout second = resources.Load<Shout>("Hello.shout");

        unloaded.Should().BeTrue();
        again.Should().BeFalse();
        first.IsDisposed.Should().BeTrue();
        second.Should().NotBeSameAs(first);
        second.IsDisposed.Should().BeFalse();
        _builder.Shouts.Loads.Should().Be(2);
    }

    [Fact]
    public void ForgetsAnObjectOnlyWhileItIsTheOneKept()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        Shout first = resources.Load<Shout>("Hello.shout");
        files.Change("Hello.shout", "again");
        resources.DeliverChanges();
        Shout second = resources.Load<Shout>("Hello.shout");

        bool forgotFirst = resources.Forget("Hello.shout", first);
        Shout kept = resources.Load<Shout>("Hello.shout");
        bool forgotSecond = resources.Forget("Hello.shout", second);
        Shout third = resources.Load<Shout>("Hello.shout");

        forgotFirst.Should().BeFalse("another object is kept for the file now");
        kept.Should().BeSameAs(second);
        forgotSecond.Should().BeTrue();
        second.IsDisposed.Should().BeFalse("forgetting leaves the object to whoever disposes it");
        first.IsDisposed.Should().BeFalse("a change drops the kept object without disposing it");
        third.Should().NotBeSameAs(second);
        _builder.Shouts.Loads.Should().Be(3);
    }

    [Fact]
    public void WritesIntoTheLastWritableSourceAndTellsAtTheNextFrame()
    {
        MemoryFileSource engine = new MemoryFileSource("Engine", false);
        MemoryFileSource game = new MemoryFileSource("Game");
        engine.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(engine).WithSource(game).Build();
        Shout before = resources.Load<Shout>("Hello.shout");
        List<string> changed = new List<string>();
        resources.Changed += path => changed.Add(path);

        resources.Write("Hello.shout", Encoding.UTF8.GetBytes("goodbye"));
        int beforeFrame = changed.Count;
        resources.DeliverChanges();
        Shout after = resources.Load<Shout>("Hello.shout");

        beforeFrame.Should().Be(0);
        changed.Should().Equal("Hello.shout");
        game.Exists("Hello.shout").Should().BeTrue();
        before.Text.Should().Be("HELLO");
        after.Text.Should().Be("GOODBYE");
    }

    [Fact]
    public void ReadsAFileAgainOnceASourceTellsOfItsChange()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        Shout before = resources.Load<Shout>("Hello.shout");
        List<string> changed = new List<string>();
        resources.Changed += path => changed.Add(path);

        files.Change("Hello.shout", "again");
        resources.DeliverChanges();
        resources.DeliverChanges();
        Shout after = resources.Load<Shout>("Hello.shout");

        changed.Should().Equal("Hello.shout");
        before.Text.Should().Be("HELLO");
        after.Text.Should().Be("AGAIN");
    }

    [Fact]
    public void ReadsAJsonFileOfNoRegisteredKind()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Settings.json", """{ "name": "Settings" }""");
        ResourceManager resources = _builder.WithSource(files).Build();

        Mood settings = resources.Load("Settings.json", TestJsonContext.Default.Mood);

        settings.Name.Should().Be("Settings");
        resources.Load("Settings.json", TestJsonContext.Default.Mood).Should().BeSameAs(settings);
    }

    [Fact]
    public void WritesAnObjectThroughItsKindsLoader()
    {
        MemoryFileSource game = new MemoryFileSource("Game");
        ResourceManager resources = _builder.WithSource(game).Build();
        Shout shout = new Shout();
        shout.Text = "QUIET";

        resources.Save("Quiet.shout", shout);

        resources.ReadText("Quiet.shout").Should().Be("quiet");
    }

    [Fact]
    public void ListsTheFilesOfEverySourceOnce()
    {
        MemoryFileSource engine = new MemoryFileSource("Engine");
        engine.Add("Moods/Dusk.fvmood", "{}");
        engine.Add("Moods/Noon.fvmood", "{}");
        engine.Add("Skies/Clear.png", "x");
        MemoryFileSource game = new MemoryFileSource("Game");
        game.Add("Moods/Dusk.fvmood", "{}");
        game.Add("Moods/Night.fvmood", "{}");
        ResourceManager resources = _builder.WithSource(engine).WithSource(game).Build();

        string[] moods = resources.List("Moods", "*.fvmood");

        moods.Should().Equal("Moods/Dusk.fvmood", "Moods/Night.fvmood", "Moods/Noon.fvmood");
    }

    [Fact]
    public void MovesAndDeletesFilesAndTellsOfEach()
    {
        MemoryFileSource game = new MemoryFileSource("Game");
        game.Add("Old.shout", "a");
        game.Add("Gone.shout", "b");
        ResourceManager resources = _builder.WithSource(game).Build();
        List<string> changed = new List<string>();
        resources.Changed += path => changed.Add(path);

        resources.Move("Old.shout", "New.shout");
        resources.Delete("Gone.shout");
        resources.DeliverChanges();

        changed.Should().Equal("Old.shout", "New.shout", "Gone.shout");
        resources.Exists("New.shout").Should().BeTrue();
        resources.Exists("Old.shout").Should().BeFalse();
        resources.Exists("Gone.shout").Should().BeFalse();
    }

    [Fact]
    public void CountsWhatItKeeps()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        resources.Load<Shout>("Hello.shout");
        ResourceStatistics statistics = new ResourceStatistics();

        resources.GetStatistics(ref statistics);

        statistics.Loaded.Should().Be(1);
        statistics.Sources.Should().Be(1);
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
