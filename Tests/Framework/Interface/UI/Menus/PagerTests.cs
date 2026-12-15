using AwesomeAssertions;
using Straylight.Framework.Interface.UI.Menus;

namespace Straylight.Framework.Interface.UI.Tests.Menus;

/// <summary>A long list a page at a time, the pages going round, the page kept while the list still reaches it.</summary>
public sealed class PagerTests
{
    [Fact]
    public void CountsThePagesOfTheItems()
    {
        Pager pager = PagerTestsBuilder.Build(3);

        pager.Count = 7;

        pager.PageCount.Should().Be(3);
        pager.HasPages.Should().BeTrue();
        pager.First.Should().Be(0);
        pager.Count = 0;
        pager.PageCount.Should().Be(1, "an empty list still shows its one page");
        pager.HasPages.Should().BeFalse();
    }

    [Fact]
    public void ThePagesGoRoundAndTellTheyTurned()
    {
        Pager pager = PagerTestsBuilder.Build(3);
        pager.Count = 7;
        int turned = 0;
        pager.Turned += () => turned++;

        pager.Previous();
        int last = pager.Page;
        pager.Next();

        last.Should().Be(2);
        pager.Page.Should().Be(0);
        pager.PageNumber.Should().Be(1);
        turned.Should().Be(2);
        pager.NextCommand.Execute(null);
        pager.First.Should().Be(3);
    }

    [Fact]
    public void ThePageShownIsKeptWhileTheListReachesIt()
    {
        Pager pager = PagerTestsBuilder.Build(3);
        pager.Count = 9;
        pager.Page = 2;

        pager.Count = 8;
        int kept = pager.Page;
        pager.Count = 4;

        kept.Should().Be(2);
        pager.Page.Should().Be(1);
        pager.Page = 5;
        pager.Page.Should().Be(1, "a page past the last is the last");
    }
}
