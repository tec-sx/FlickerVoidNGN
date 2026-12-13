using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class HandleTests
{
    [Fact]
    public void KeepsItsRowAndGenerationInFourBytes()
    {
        Handle handle = new Handle(70000, 9);

        handle.Index.Should().Be(70000);
        handle.Generation.Should().Be(9);
        handle.Value.Should().Be((9u << 24) | 70000u);
        System.Runtime.CompilerServices.Unsafe.SizeOf<Handle>().Should().Be(4);
    }

    [Fact]
    public void NoneIsZeroAndMatchesNothingElse()
    {
        Handle handle = new Handle(0, 1);

        Handle.None.Value.Should().Be(0);
        Handle.None.IsNone.Should().BeTrue();
        handle.IsNone.Should().BeFalse();
        (handle == Handle.None).Should().BeFalse();
        (handle == new Handle(0, 1)).Should().BeTrue();
    }
}
