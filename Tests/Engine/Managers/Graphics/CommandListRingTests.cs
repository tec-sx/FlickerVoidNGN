using Straylight.Engine.Managers.Graphics.Commands;

namespace Straylight.Engine.Managers.Graphics.Tests;

public sealed class CommandListRingTests : IDisposable
{
    private readonly CommandListRingTestsBuilder _builder = new CommandListRingTestsBuilder();

    [Fact]
    public void HandsOutEachListInTurnAndThenTheFirstAgain()
    {
        using CommandListRing ring = _builder.Build(3);

        CommandList[] lists = new CommandList[] { ring.Next(), ring.Next(), ring.Next(), ring.Next() };

        lists[0].Should().NotBeSameAs(lists[1], "a frame's list waits only for the frame that used it three frames before");
        lists[1].Should().NotBeSameAs(lists[2]);
        lists[0].Should().NotBeSameAs(lists[2]);
        lists[3].Should().BeSameAs(lists[0]);
    }

    [Fact]
    public void DisposingTheRingReleasesEveryList()
    {
        CommandListRing ring = _builder.Build(3);
        ring.Next();

        ring.Dispose();
        List<string> errors = _builder.CloseDevice();

        errors.Should().BeEmpty("validation reports any command pool still alive when the device closes");
    }

    public void Dispose()
    {
        _builder.Dispose();
    }
}
