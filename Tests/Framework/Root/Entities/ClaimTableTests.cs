namespace Straylight.Framework.Entities.Tests;

public class ClaimTableTests
{
    private static readonly Entity Bench = new Entity(1, 1);
    private static readonly Entity Chair = new Entity(2, 1);
    private static readonly Entity Ada = new Entity(3, 1);
    private static readonly Entity Bram = new Entity(4, 1);

    [Fact]
    public void APlaceIsOneHoldersUntilItIsGivenUp()
    {
        ClaimTable claims = new ClaimTable();

        bool first = claims.Take(Bench, 0, Ada, 0, ClaimTable.Forever);
        bool second = claims.Take(Bench, 0, Bram, 100, ClaimTable.Forever);
        bool beside = claims.Take(Bench, 1, Bram, 100, ClaimTable.Forever);
        Entity holder = claims.GetHolder(Bench, 0, 100);
        claims.Release(Ada);

        first.Should().BeTrue();
        second.Should().BeFalse();
        beside.Should().BeTrue();
        holder.Should().Be(Ada);
        claims.IsFree(Bench, 0, Entity.None, 100).Should().BeTrue();
        claims.GetHolder(Bench, 1, 100).Should().Be(Bram);
    }

    [Fact]
    public void WhoTakesAnotherPlaceGivesUpTheFirst()
    {
        ClaimTable claims = new ClaimTable();
        claims.Take(Bench, 0, Ada, 0, ClaimTable.Forever);

        claims.Take(Chair, 0, Ada, 1, ClaimTable.Forever);

        claims.GetHolder(Bench, 0, 1).IsNone.Should().BeTrue();
        claims.GetHolder(Chair, 0, 1).Should().Be(Ada);
        claims.Count.Should().Be(1);
    }

    [Fact]
    public void AClaimWhoseTimeIsOverHoldsNothingAndTheNextTakesThePlace()
    {
        ClaimTable claims = new ClaimTable();
        claims.Take(Bench, 0, Ada, 0, 5);
        claims.Take(Chair, 0, Bram, 0, ClaimTable.Forever);

        bool early = claims.Take(Bench, 0, Bram, 4, ClaimTable.Forever);
        Entity kept = claims.GetHolder(Chair, 0, 4);
        bool late = claims.Take(Bench, 0, Bram, 6, ClaimTable.Forever);

        early.Should().BeFalse();
        kept.Should().Be(Bram, "one who does not get a place keeps the one they had");
        late.Should().BeTrue();
        claims.GetHolder(Bench, 0, 6).Should().Be(Bram);
        claims.Release(Ada).Should().BeFalse();
    }

    [Fact]
    public void ManyHoldersComeAndGoAndEachKeepsTheirOwn()
    {
        ClaimTable claims = new ClaimTable();
        for (int i = 0; i < 100; i++)
        {
            claims.Take(Bench, i, new Entity(100 + i, 1), 0, ClaimTable.Forever).Should().BeTrue();
        }

        for (int i = 0; i < 100; i += 2)
        {
            claims.Release(new Entity(100 + i, 1));
        }

        for (int i = 1; i < 100; i += 2)
        {
            claims.GetHolder(Bench, i, 0).Should().Be(new Entity(100 + i, 1));
        }

        claims.Count.Should().Be(50);
    }
}
