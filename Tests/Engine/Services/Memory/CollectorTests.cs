using System.Runtime.CompilerServices;
using Straylight.Engine.Services.Memory;

namespace Straylight.Engine.Services.Tests.Memory;

[CollectionDefinition(nameof(CollectorTests), DisableParallelization = true)]
public sealed class CollectorTestsCollection
{
}

/// <summary>Holding the collector off holds it off for the whole test program, so these run alone.</summary>
[Collection(nameof(CollectorTests))]
public class CollectorTests
{
    private readonly MemoryManagerTestsBuilder _builder = new MemoryManagerTestsBuilder();

    [Fact]
    public void HoldsTheCollectorOffUntilReleased()
    {
        using MemoryManager memory = _builder.WithPlayBudget(64L * 1024 * 1024).Build();

        bool held = memory.HoldCollector();
        int collections = GC.CollectionCount(0);
        byte[][] garbage = MakeGarbage(4 * 1024 * 1024);
        memory.EndFrame();
        bool stillHeld = memory.IsCollectorHeld;
        int during = GC.CollectionCount(0) - collections;
        memory.ReleaseCollector();

        held.Should().BeTrue();
        stillHeld.Should().BeTrue();
        during.Should().Be(0);
        garbage.Length.Should().BeGreaterThan(0);
        memory.IsCollectorHeld.Should().BeFalse();
    }

    [Fact]
    public void HoldingAgainCollectsAndStartsTheBudgetAnew()
    {
        using MemoryManager memory = _builder.WithPlayBudget(32L * 1024 * 1024).Build();
        memory.HoldCollector();
        WeakReference dropped = DropGarbage(20 * 1024 * 1024);

        bool held = memory.HoldCollector();
        byte[][] more = MakeGarbage(20 * 1024 * 1024);
        memory.EndFrame();
        bool stillHeld = memory.IsCollectorHeld;
        memory.ReleaseCollector();

        held.Should().BeTrue();
        dropped.IsAlive.Should().BeFalse("what was let go is collected");
        more.Length.Should().BeGreaterThan(0);
        stillHeld.Should().BeTrue("the two together are more than the budget, each alone is not");
    }

    [Fact]
    public void ABudgetUsedUpLetsTheCollectorRunAgainAndSaysSo()
    {
        using MemoryManager memory = _builder.WithPlayBudget(16L * 1024 * 1024).Build();
        MemoryStatistics statistics = new MemoryStatistics();
        memory.HoldCollector();

        byte[][] garbage = MakeGarbage(64 * 1024 * 1024);
        memory.EndFrame();
        memory.GetStatistics(ref statistics);

        garbage.Length.Should().BeGreaterThan(0);
        memory.IsCollectorHeld.Should().BeFalse();
        statistics.CollectionsWhileHeld.Should().BeGreaterThan(0);
        _builder.Output.Count.Should().BeGreaterThan(0);
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference DropGarbage(int bytes)
    {
        return new WeakReference(MakeGarbage(bytes));
    }

    private static byte[][] MakeGarbage(int bytes)
    {
        int count = bytes / 8192;
        byte[][] pieces = new byte[count][];
        for (int index = 0; index < count; index++)
        {
            pieces[index] = new byte[8000];
        }

        return pieces;
    }
}
