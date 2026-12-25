using Straylight.Engine.Services.Common;

namespace Straylight.Engine.Services.Tests.Common;

public class MainThreadTests
{
    [Fact]
    public void KnowsTheThreadThatMadeIt()
    {
        MainThread main = MainThread.Here();
        bool onOther = true;

        Thread other = new Thread(() => onOther = main.IsCurrent);
        other.Start();
        other.Join();

        main.IsCurrent.Should().BeTrue();
        onOther.Should().BeFalse();
    }

#if DEBUG
    [Fact]
    public void RefusesAnotherThreadAtADoorInDevelopmentBuilds()
    {
        MainThread main = MainThread.Here();
        Exception? thrown = null;

        Thread other = new Thread(() => thrown = Record.Exception(() => main.Assert()));
        other.Start();
        other.Join();
        Action onItsOwn = () => main.Assert();

        thrown.Should().BeOfType<InvalidOperationException>().Which.Message.Should().Be("This is called on the main thread only.");
        onItsOwn.Should().NotThrow();
    }
#endif
}
