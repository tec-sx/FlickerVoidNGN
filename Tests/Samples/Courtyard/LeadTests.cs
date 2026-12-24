using System.Numerics;
using Straylight.Extensions.Acts;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The player leads a keeper by the arm, another asked along on the other side, all of it asked for by offers.</summary>
public sealed class LeadTests : IDisposable
{
    private readonly KeeperActTestsBuilder _builder = new KeeperActTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void ThePlayerOffersAKeeperTheirArmWalksWithThemAndAThirdAndLetsThemGo()
    {
        Game game = _builder.WithPlace(2, -5, 0.9f, 6).WithPlace(4, -3.6f, 0.9f, 6.4f).WithPlace(3, -2.4f, 0.9f, 7.6f).Build();
        ActTable acts = KeeperActTestsBuilder.ActsOf(game);
        Entity ada = game.Player;
        Entity bram = game.Names.Find(new EntityId(3));
        Entity cleo = game.Names.Find(new EntityId(4));

        bool offered = KeeperActTestsBuilder.Ask(game, cleo, "Input.Use");
        int run = KeeperActTestsBuilder.RunUntil(game, acts, ada, ActStateType.Hold);
        float held = HandToArm(game, ada, cleo);
        bool asked = KeeperActTestsBuilder.Ask(game, bram, "Input.Ask");
        KeeperActTestsBuilder.Run(game, 9);
        bool isThree = !acts.GetCast(run)[2].IsNone;

        game.Navigation.Movers.MoveTo(ada, new Vector3(3, 0, 6.5f), false);
        float farthest = 0;
        float farthestThird = 0;
        float fastest = 0;
        for (int step = 0; step < 50; step++)
        {
            Vector3 before = game.Transforms.GetWorldPosition(cleo);
            KeeperActTestsBuilder.Run(game, 0.1f);
            fastest = MathF.Max(fastest, Vector3.Distance(before, game.Transforms.GetWorldPosition(cleo)) / 0.1f);
            farthest = MathF.Max(farthest, HandToArm(game, ada, cleo));
            farthestThird = MathF.Max(farthestThird, HandToArm(game, bram, ada));
        }

        KeeperActTestsBuilder.Run(game, 2);
        float walked = Vector3.Distance(game.Transforms.GetWorldPosition(cleo), new Vector3(-3.6f, 0.9f, 6.4f));
        bool left = KeeperActTestsBuilder.Ask(game, bram, "Input.Ask");
        KeeperActTestsBuilder.Run(game, 5);
        bool isTwo = acts.GetCast(run)[2].IsNone;
        bool ended = KeeperActTestsBuilder.Ask(game, cleo, "Input.Use");
        KeeperActTestsBuilder.Run(game, 6);

        offered.Should().BeTrue();
        held.Should().BeLessThan(0.05f, "the leader's hand is on her arm");
        asked.Should().BeTrue();
        isThree.Should().BeTrue();
        farthest.Should().BeLessThan(0.08f, "the hand stays on the arm as they walk");
        farthestThird.Should().BeLessThan(0.08f);
        fastest.Should().BeLessThan(2.7f, "nobody is dragged");
        walked.Should().BeGreaterThan(5);
        left.Should().BeTrue();
        isTwo.Should().BeTrue();
        ended.Should().BeTrue();
        acts.TryFindRun(ada, out _, out _).Should().BeFalse();
        acts.TryFindRun(cleo, out _, out _).Should().BeFalse();
    }

    private static float HandToArm(Game game, Entity who, Entity other)
    {
        return Vector3.Distance(KeeperActTestsBuilder.Joint(game, who, "hand_l"), KeeperActTestsBuilder.Joint(game, other, "lowerarm_r"));
    }
}
