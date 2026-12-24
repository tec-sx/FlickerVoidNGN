using System.IO;
using System.Numerics;
using Straylight.Framework;
using Straylight.Framework.Entities;

namespace Straylight.Samples.Courtyard.Tests;

/// <summary>The yard played by clicks alone: the crate is taken where it lies, put where the ground is clicked, taken again and thrown.</summary>
public sealed class CarryingHandTests
{
    [Fact]
    public void ClicksTakeTheCratePutItWhereTheGroundIsClickedAndThrowIt()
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
        CarryingHand hand = new CarryingHand(game, new EntityId(0x13));
        Vector3 start = Vector3.Zero;
        for (int i = 0; i < 1800 && !hand.IsDone; i++)
        {
            hand.Update(1 / 60f);
            game.Engine.Time.Advance(TimeSpan.FromSeconds(1.0 / 60));
            game.RunFrame();
            if (i == 0)
            {
                start = game.Transforms.GetWorldPosition(game.Names.Find(new EntityId(0x13)));
            }
        }

        hand.IsDone.Should().BeTrue();
        Vector3.Distance(hand.PutAt, start).Should().BeGreaterThan(0.4f, "it was put elsewhere than it was found");
        hand.PutAt.Y.Should().BeApproximately(0, 0.1f, "it stands on the ground");
    }
}
