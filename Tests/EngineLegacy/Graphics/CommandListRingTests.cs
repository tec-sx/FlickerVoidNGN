using FlickerVoid.EngineLegacy.Graphics.Commands;

namespace FlickerVoid.EngineLegacy.Graphics.Tests;

public sealed class CommandListRingTests
{
    private readonly CommandListRingTestsBuilder _builder = new();

    [Fact]
    public void HandsOutEachListInTurnAndThenTheFirstAgain()
    {
        using CommandListRing ring = _builder.Build(3);

        ICommandList[] lists = [ring.Next(), ring.Next(), ring.Next(), ring.Next()];

        lists.Take(3).Should().OnlyHaveUniqueItems("a frame's list waits only for the frame that used it three frames before");
        lists[3].Should().BeSameAs(lists[0]);
    }

    [Fact]
    public void DisposesEveryList()
    {
        CommandListRing ring = _builder.Build(3);
        ICommandList[] lists = [ring.Next(), ring.Next(), ring.Next()];

        ring.Dispose();

        foreach (ICommandList list in lists)
        {
            list.Received(1).Dispose();
        }
    }
}
