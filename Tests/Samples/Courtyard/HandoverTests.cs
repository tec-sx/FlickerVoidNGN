using System.Numerics;
using Straylight.Extensions.Acts;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Kits.Interaction;
using Straylight.Kits.Inventory;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>A keeper hands the player an apple, asked for by an offer.</summary>
public sealed class HandoverTests : IDisposable
{
    private readonly KeeperActTestsBuilder _builder = new KeeperActTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Fact]
    public void AKeeperHandsThePlayerTheAppleTheyAskedFor()
    {
        Game game = _builder.WithPlace(2, -2.2f, 0.9f, 5.5f).Build();
        ActTable acts = KeeperActTestsBuilder.ActsOf(game);
        Entity ada = game.Player;
        Entity bram = game.Names.Find(new EntityId(3));
        Entity apple = game.Names.Find(new EntityId(0x18));

        bool asked = game.Modules.Get<InteractionKit>().Interactions.Request(ada, bram, game.Tags.Get("Input.Ask"));
        int run = RunUntil(game, acts, ada, ActStateType.Enter);

        // Her last step lands as the act begins; from then on the foot is planted.
        KeeperActTestsBuilder.Run(game, 0.4f);
        Vector3 feet = KeeperActTestsBuilder.Joint(game, ada, "foot_l");
        KeeperActTestsBuilder.Run(game, 1.05f);
        Vector3 given = KeeperActTestsBuilder.Joint(game, bram, "hand_r");
        Vector3 taken = KeeperActTestsBuilder.Joint(game, ada, "hand_r");
        Vector3 toBram = Vector3.Normalize(KeeperActTestsBuilder.Joint(game, bram, "pelvis") - KeeperActTestsBuilder.Joint(game, ada, "pelvis"));
        float faces = Vector3.Dot(KeeperActTestsBuilder.Facing(game, ada, "pelvis"), toBram);
        float isFaced = Vector3.Dot(KeeperActTestsBuilder.Facing(game, bram, "pelvis"), -toBram);
        Vector3 before = game.Transforms.GetWorldPosition(apple);
        KeeperActTestsBuilder.Run(game, 0.1f);
        Vector3 after = game.Transforms.GetWorldPosition(apple);
        Vector3 stands = KeeperActTestsBuilder.Joint(game, ada, "foot_l");
        KeeperActTestsBuilder.Run(game, 2.2f);

        asked.Should().BeTrue();
        run.Should().NotBe(0);
        Vector3.Distance(given, taken).Should().BeInRange(0.12f, 0.3f, "the apple is between the two wrists");
        faces.Should().BeGreaterThan(0.95f);
        isFaced.Should().BeGreaterThan(0.95f);
        Vector3.Distance(before, after).Should().BeLessThan(0.08f, "it goes from hand to hand where they meet");
        Vector3.Distance(feet, stands).Should().BeLessThan(0.02f, "nobody slides");
        game.Entities.IsAlive(apple).Should().BeFalse("it is in her bag");
        Inventories bags = game.Modules.Get<InventoryKit>().Inventories;
        bags.Count(ada, bags.FindItem(game.Tags.Get("Item.Apple"))!).Should().Be(1);
        acts.TryFindRun(ada, out _, out _).Should().BeFalse();
    }

    private static int RunUntil(Game game, ActTable acts, Entity who, ActStateType state)
    {
        for (int frame = 0; frame < 900; frame++)
        {
            KeeperActTestsBuilder.Run(game, 1 / 60f);
            int run;
            if (acts.TryFindRun(who, out run, out _) && acts.GetState(run) == state)
            {
                return run;
            }
        }

        return 0;
    }
}
