using System.IO;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Extensions.Props;
using Straylight.Extensions.Props.Seats;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The yard's bench, sat on by a click, its sitter's feet on the ground.</summary>
public sealed class SittingTests
{
    [Fact]
    public void AClickOnTheBenchSitsThePlayerDownAndAWalkGetsThemUp()
    {
        string content = Path.Combine(AppContext.BaseDirectory, "Content");
        using CourtyardSetup setup = new CourtyardSetup();
        GameOptions options = new GameOptions();
        setup.Configure(options, content);
        options.StartScene = "Scenes/Courtyard.slscene";
        options.Engine.ManualTime = true;

        // The paths' ground is built within the frames it takes, however fast they run.
        options.Engine.Workers = 0;
        options.Engine.Input = true;
        options.InputMap = "Input/Courtyard.slinput";
        using Game game = Game.Create(options);
        Run(game, 0.5f);
        Entity bench = game.Names.Find(new EntityId(0x18));
        Entity player = game.Player;

        PropSeats seats = game.Modules.Get<PropsExtension>().Props.Seats;
        bool sent = false;
        for (int i = 0; i < 20 && !sent; i++)
        {
            Program.Click(game, game.Transforms.GetWorldPosition(bench) + new Vector3(0, 0.44f, 0));
            Run(game, 0.1f);
            game.Engine.Input!.Events.Add(InputEvent.ButtonUp(MouseButton.Left));
            Run(game, 0.4f);
            sent = seats.GetState(player) != SeatStateType.None;
        }

        for (int i = 0; i < 60 && seats.GetState(player) == SeatStateType.Coming; i++)
        {
            Run(game, 0.5f);
        }

        // Longer than a keeper sits and rests, as the player is a keeper too.
        Run(game, 12);
        SeatStateType sits = seats.GetState(player);
        Vector3 hip = Joint(game, player, "thigh_l");
        Vector3 left = Joint(game, player, "foot_l");
        Vector3 right = Joint(game, player, "foot_r");
        Vector3 knee = Joint(game, player, "calf_l");
        game.Navigation.Movers.MoveTo(player, new Vector3(-2, 0, -4), false);
        Run(game, 3);

        sent.Should().BeTrue();
        sits.Should().Be(SeatStateType.Seated);
        hip.Y.Should().BeApproximately(0.545f, 0.02f, "the hip is a thigh's half over the bench");
        left.Y.Should().BeApproximately(0.08f, 0.01f, "the ankle is as high as when they stand");
        right.Y.Should().BeApproximately(0.08f, 0.01f);
        MathF.Abs(knee.Y - hip.Y).Should().BeLessThan(0.08f, "the thigh lies on the bench");
        seats.GetState(player).Should().Be(SeatStateType.None);
        Vector3.Distance(game.Navigation.Movers.GetGround(player), game.Transforms.GetWorldPosition(bench)).Should().BeGreaterThan(1);
    }

    private static Vector3 Joint(Game game, Entity who, string joint)
    {
        Vector3 place;
        game.Animation.Animators.TryGetJoint(who, joint, out place, out _).Should().BeTrue();
        return place;
    }

    private static void Run(Game game, float seconds)
    {
        for (float time = 0; time < seconds; time += 1 / 60f)
        {
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
        }
    }
}
