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
        files.Add("Moods/Dusk.slmood", """{ "name": "Dusk", "exposure": 0.5 }""");
        ResourceManager resources = _builder.WithSource(files).Build();

        Mood first = resources.Load<Mood>("Moods/Dusk.slmood");
        Mood second = resources.Load<Mood>("moods/../Moods/Dusk.slmood".Replace("moods/../", ""));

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
        engine.Add("Moods/Dusk.slmood", """{ "name": "Engine's" }""");
        engine.Add("Moods/Noon.slmood", """{ "name": "Noon" }""");
        MemoryFileSource game = new MemoryFileSource("Game");
        game.Add("Moods/Dusk.slmood", """{ "name": "Game's" }""");
        ResourceManager resources = _builder.WithSource(engine).WithSource(game).Build();

        Mood dusk = resources.Load<Mood>("Moods/Dusk.slmood");
        Mood noon = resources.Load<Mood>("Moods/Noon.slmood");

        dusk.Name.Should().Be("Game's");
        noon.Name.Should().Be("Noon");
    }

    [Fact]
    public void AMissingOrBrokenFileThrowsWithItsPath()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Broken.slmood", "{ not json");
        ResourceManager resources = _builder.WithSource(files).Build();

        Action missing = () => resources.Load<Mood>("Missing.slmood");
        Action broken = () => resources.Load<Mood>("Broken.slmood");
        bool loaded = resources.TryLoad("Broken.slmood", out Mood? mood, out string? problem);

        missing.Should().Throw<ResourceException>().Which.Path.Should().Be("Missing.slmood");
        broken.Should().Throw<ResourceException>().Which.Path.Should().Be("Broken.slmood");
        loaded.Should().BeFalse();
        mood.Should().BeNull();
        problem.Should().StartWith("Broken.slmood:");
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

        files.Add("Models/Crate.slmodel", bytes);
        ResourceManager resources = _builder.WithSource(files).Build();
        Stream file = resources.Open("Models/Crate.slmodel");
        file.Position = 10;

        NativeBuffer<byte> buffer = resources.ReadNative(file, "Models/Crate.slmodel", MemoryTagType.Meshes);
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

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void KeepsTheOldFileWhenASaveFailsHalfWay(bool onDisk)
    {
        string root = Path.Combine(Path.GetTempPath(), "straylight-saves-" + Guid.NewGuid().ToString("N"));
        IFileSource game = new MemoryFileSource("Game");
        if (onDisk)
        {
            game = new FolderSource(root, false);
        }

        ResourceManager resources = _builder.WithSource(game).Build();
        Shout shout = new Shout();
        shout.Text = "THE FIRST SAVE";
        resources.Save("Quiet.shout", shout);
        List<string> changed = new List<string>();
        resources.Changed += path => changed.Add(path);
        resources.DeliverChanges();
        changed.Clear();

        shout.Text = "A SECOND SAVE THAT FAILS";
        _builder.Shouts.SaveFault = new IOException("The disk is full.");
        Action save = () => resources.Save("Quiet.shout", shout);

        save.Should().Throw<IOException>();
        resources.ReadText("Quiet.shout").Should().Be("the first save", "a save that fails leaves the file as it was");
        resources.DeliverChanges();
        changed.Should().BeEmpty("nothing changed");
        if (onDisk)
        {
            Directory.GetFiles(root).Should().HaveCount(1);
            Directory.Delete(root, true);
        }
    }

    [Fact]
    public void ListsTheFilesOfEverySourceOnce()
    {
        MemoryFileSource engine = new MemoryFileSource("Engine");
        engine.Add("Moods/Dusk.slmood", "{}");
        engine.Add("Moods/Noon.slmood", "{}");
        engine.Add("Skies/Clear.png", "x");
        MemoryFileSource game = new MemoryFileSource("Game");
        game.Add("Moods/Dusk.slmood", "{}");
        game.Add("Moods/Night.slmood", "{}");
        ResourceManager resources = _builder.WithSource(engine).WithSource(game).Build();

        string[] moods = resources.List("Moods", "*.slmood");

        moods.Should().Equal("Moods/Dusk.slmood", "Moods/Night.slmood", "Moods/Noon.slmood");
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

    [Theory]
    [InlineData(typeof(OverflowException))]
    [InlineData(typeof(ArgumentException))]
    [InlineData(typeof(InvalidOperationException))]
    [InlineData(typeof(IndexOutOfRangeException))]
    [InlineData(typeof(InvalidDataException))]
    public void WhateverALoaderThrowsOnADamagedFileIsTheFilesProblem(Type thrown)
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Damaged.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        _builder.Shouts.Fault = (Exception)Activator.CreateInstance(thrown, "the header asks for too much")!;

        bool loaded = resources.TryLoad("Damaged.shout", out Shout? shout, out string? problem);
        Action load = () => resources.Load<Shout>("Damaged.shout");

        loaded.Should().BeFalse();
        shout.Should().BeNull();
        problem.Should().StartWith("Damaged.shout:").And.Contain("the header asks for too much");
        load.Should().Throw<ResourceException>().Which.Path.Should().Be("Damaged.shout");
    }

    [Fact]
    public void LetsRunningOutOfMemoryThrough()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Huge.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        _builder.Shouts.Fault = new OutOfMemoryException();

        Action load = () => resources.TryLoad("Huge.shout", out Shout? shout, out string? problem);

        load.Should().Throw<OutOfMemoryException>();
    }

    [Fact]
    public void ADamagedFileIsReadAgainOnceItIsWhole()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Mended.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        _builder.Shouts.Fault = new OverflowException();
        resources.TryLoad("Mended.shout", out Shout? broken, out string? problem);
        _builder.Shouts.Fault = null;

        Shout mended = resources.Load<Shout>("Mended.shout");

        mended.Text.Should().Be("HELLO");
    }

    [Fact]
    public void TwoThreadsAskingForOneFileLoadItOnce()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        ShoutLoader loader = _builder.Shouts;
        loader.Gate = new ManualResetEventSlim(false);
        Shout? first = null;
        Shout? second = null;
        Thread one = new Thread(() => first = resources.Load<Shout>("Hello.shout"));
        Thread two = new Thread(() => second = resources.Load<Shout>("Hello.shout"));

        one.Start();
        loader.Entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).Should().BeTrue();
        two.Start();
        bool enteredTwice = loader.Entered.Wait(TimeSpan.FromMilliseconds(300), TestContext.Current.CancellationToken);
        loader.Gate.Set();
        one.Join();
        two.Join();

        enteredTwice.Should().BeFalse("the second thread waits for the first one's load");
        loader.Loads.Should().Be(1);
        first.Should().NotBeNull();
        second.Should().BeSameAs(first);
    }

    [Fact]
    public void ALoadThatReadTheFileBeforeItChangedIsNotKept()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "A");
        ResourceManager resources = _builder.WithSource(files).Build();
        ShoutLoader loader = _builder.Shouts;
        loader.Gate = new ManualResetEventSlim(false);
        Shout? early = null;
        Thread worker = new Thread(() => early = resources.Load<Shout>("Hello.shout"));

        worker.Start();
        loader.Entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).Should().BeTrue();
        files.Change("Hello.shout", "B");
        resources.NotifyChanged("Hello.shout");
        resources.DeliverChanges();
        loader.Gate.Set();
        worker.Join();
        loader.Gate = null;
        Shout later = resources.Load<Shout>("Hello.shout");

        early!.Text.Should().Be("A", "its caller still gets what it read");
        later.Text.Should().Be("B");
        resources.Load<Shout>("Hello.shout").Should().BeSameAs(later);
    }

    [Fact]
    public void AThreadWaitingForAFailedLoadReadsTheFileItself()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Hello.shout", "hello");
        ResourceManager resources = _builder.WithSource(files).Build();
        ShoutLoader loader = _builder.Shouts;
        loader.Gate = new ManualResetEventSlim(false);
        loader.Fault = new OverflowException();
        string? firstProblem = null;
        string? secondProblem = null;
        Thread one = new Thread(() => resources.TryLoad("Hello.shout", out Shout? none, out firstProblem));
        Thread two = new Thread(() => resources.TryLoad("Hello.shout", out Shout? none, out secondProblem));

        one.Start();
        loader.Entered.Wait(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken).Should().BeTrue();
        two.Start();
        Thread.Sleep(100);
        loader.Gate.Set();
        one.Join();
        two.Join();

        firstProblem.Should().StartWith("Hello.shout:");
        secondProblem.Should().StartWith("Hello.shout:");
        loader.Loads.Should().Be(2);
    }

    [Fact]
    public void AFileThatLoadsItselfIsAProblemNotAWaitForEver()
    {
        MemoryFileSource files = new MemoryFileSource("Game");
        files.Add("Self.shout", "@Self.shout");
        files.Add("Outer.shout", "@Inner.shout");
        files.Add("Inner.shout", "inner");
        ResourceManager resources = _builder.WithSource(files).Build();
        _builder.Shouts.Resources = resources;

        bool loaded = resources.TryLoad("Self.shout", out Shout? self, out string? problem);
        Shout outer = resources.Load<Shout>("Outer.shout");

        loaded.Should().BeFalse();
        problem.Should().Contain("Self.shout").And.Contain("come back to it");
        outer.Text.Should().Be("INNER");
    }

    [Fact]
    public void AFileThatMayNotBeReadIsAProblemToo()
    {
        IFileSource locked = Substitute.For<IFileSource>();
        locked.Exists("Locked.shout").Returns(true);
        locked.OpenRead("Locked.shout").Returns(call => throw new UnauthorizedAccessException("Access to the path is denied."));
        ResourceManager resources = _builder.WithSource(locked).Build();

        bool loaded = resources.TryLoad("Locked.shout", out Shout? shout, out string? problem);
        Action read = () => resources.ReadBytes("Locked.shout");

        loaded.Should().BeFalse();
        problem.Should().StartWith("Locked.shout:").And.Contain("denied");
        read.Should().Throw<ResourceException>();
    }

    public void Dispose()
    {
        _builder.Dispose();
    }

#if DEBUG
    [Fact]
    public void DeliversChangesOnTheMainThreadOnlyInDevelopmentBuilds()
    {
        MemoryFileSource files = new MemoryFileSource("Files");
        ResourceManager resources = _builder.WithSource(files).Build();
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => resources.DeliverChanges()));
        other.Start();
        other.Join();

        thrown.Should().BeOfType<InvalidOperationException>();
    }
#endif
}
