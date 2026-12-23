using System.Numerics;
using Straylight.Extensions.Acts;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Extensions.Props;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Kits.Handling;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The player and the keepers carry the yard's crate between them, asked for by the crate's offer.</summary>
public sealed class CarryTogetherTests : IDisposable
{
    private const string Carry = "Acts/Carry.slact";
    private readonly KeeperActTestsBuilder _builder = new KeeperActTestsBuilder();

    public void Dispose()
    {
        _builder.Dispose();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ThreeOrFourLiftTheCrateWalkWithItAndSetItDown(bool isFour)
    {
        _builder.WithPlace(2, 0.2f, 0.9f, 2.4f).WithPlace(3, 2.6f, 0.9f, 4.2f).WithPlace(4, 0.6f, 0.9f, 4);
        if (isFour)
        {
            _builder.WithKeeper(0x7a, 3.6f, 0.9f, 3.9f);
        }

        Game game = _builder.WithProp(0x13, 1.4f, 0, 4.2f).Build();
        ActTable acts = KeeperActTestsBuilder.ActsOf(game);
        PropTable props = game.Modules.Get<PropsExtension>().Props;
        Entity ada = game.Player;
        Entity crate = game.Names.Find(new EntityId(0x13));

        bool asked = KeeperActTestsBuilder.Ask(game, crate, "Input.Ask");
        int run = KeeperActTestsBuilder.RunUntil(game, acts, ada, ActStateType.Hold);
        run.Should().NotBe(0);
        KeeperActTestsBuilder.Run(game, 0.5f);
        string version = acts.GetVersion(run);
        Vector3 lifted = game.Transforms.GetWorldPosition(crate);
        float held = FarthestHand(game, acts.GetCast(run), crate);

        game.Navigation.Movers.MoveTo(ada, new Vector3(-3, 0, 6.5f), false);
        float farthest = 0;
        float lowest = 1;
        for (int step = 0; step < 60; step++)
        {
            KeeperActTestsBuilder.Run(game, 0.1f);
            farthest = MathF.Max(farthest, FarthestHand(game, acts.GetCast(run), crate));
            lowest = MathF.Min(lowest, game.Transforms.GetWorldPosition(crate).Y);
        }

        Vector3 carried = game.Transforms.GetWorldPosition(crate);
        bool ended = KeeperActTestsBuilder.Ask(game, crate, "Input.Use");
        KeeperActTestsBuilder.Run(game, 7.5f);
        Vector3 down = game.Transforms.GetWorldPosition(crate);

        asked.Should().BeTrue();
        version.Should().Be(isFour ? "Four" : "Two or three");
        lifted.Y.Should().BeInRange(0.45f, 0.6f);
        held.Should().BeLessThan(0.05f, "every hand is on its grip");
        farthest.Should().BeLessThan(0.12f, "the hands stay on the crate as they walk and turn");
        lowest.Should().BeGreaterThan(0.4f);
        Vector3.Distance(lifted, carried).Should().BeGreaterThan(2.5f);
        ended.Should().BeTrue();
        acts.TryFindRun(ada, out _, out _).Should().BeFalse();
        down.Y.Should().BeInRange(-0.02f, 0.05f, "it stands on the ground again");
        props.Holds.IsHeld(crate).Should().BeFalse();
        game.Physics.GetVelocity(crate).Length().Should().BeLessThan(0.05f);
        game.Modules.Get<HandlingKit>().Hands.CanCarry(crate).Should().BeTrue("it is a crate as before");
    }

    [Fact]
    public void ACrateInSomebodysHandsIsNotCarriedTogetherAndSaysSo()
    {
        Game game = _builder.WithPlace(2, 0.2f, 0.9f, 2.4f).WithPlace(3, 1.4f, 0.9f, 3.4f).WithPlace(4, 0.6f, 0.9f, 4).WithProp(0x13, 1.4f, 0, 4.2f).Build();
        Entity bram = game.Names.Find(new EntityId(3));
        Entity crate = game.Names.Find(new EntityId(0x13));
        bool taken = game.Modules.Get<HandlingKit>().Hands.PickUp(bram, crate);

        ActRefusal why;
        Dictionary<string, Entity> cast = new Dictionary<string, Entity> { ["Crate"] = crate };
        bool can = KeeperActTestsBuilder.ActsOf(game).CanStart(Carry, game.Player, crate, cast, out why);
        ActFile file = game.Modules.Get<ActsExtension>().Library.Find(Carry)!;

        taken.Should().BeTrue();
        can.Should().BeFalse();
        why.Describe(file, game.Names).Should().Be("Apple Crate is in somebody's hands, sat on or broken.");
    }

    // How far the hand that holds it is from the crate's middle line at the height of the grips, beyond where the grip lies.
    private static float FarthestHand(Game game, ReadOnlySpan<Entity> cast, Entity crate)
    {
        float farthest = 0;
        for (int role = 0; role < 4; role++)
        {
            if (cast[role].IsNone)
            {
                continue;
            }

            float left = ToSide(game, cast[role], "hand_l", crate);
            float right = ToSide(game, cast[role], "hand_r", crate);
            farthest = MathF.Max(farthest, MathF.Min(left, right));
        }

        return farthest;
    }

    // The way from a hand to the nearest place of the crate where a grip may be: 27 cm beside its middle, 52 over its foot.
    private static float ToSide(Game game, Entity who, string hand, Entity crate)
    {
        Matrix4x4 world = game.Transforms.GetWorld(crate);
        Matrix4x4.Invert(world, out Matrix4x4 back);
        Vector3 at = Vector3.Transform(KeeperActTestsBuilder.Joint(game, who, hand), back);
        float across = MathF.Abs(MathF.Max(MathF.Abs(at.X), MathF.Abs(at.Z)) - 0.27f);
        return MathF.Sqrt((across * across) + ((at.Y - 0.52f) * (at.Y - 0.52f)));
    }
}
