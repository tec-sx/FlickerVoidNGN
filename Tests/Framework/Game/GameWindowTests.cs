using Silk.NET.SDL;

using Straylight.Engine.Managers.Graphics.Scene;
using Straylight.Engine.Managers.Graphics.Windowing;
using Straylight.Framework.Presentation.Graphics.Views;

using SdlEvent = Silk.NET.SDL.Event;
using Window = Straylight.Engine.Managers.Graphics.Windowing.Window;

namespace Straylight.Framework.Tests;

[Collection(nameof(GameCollectorTests))]
public sealed class GameWindowTests : IDisposable
{
    private const float Frame = 0.02f;

    private readonly Sdl _sdl = Sdl.GetApi();

    public void Dispose()
    {
        _sdl.Dispose();
    }

    [Theory]
    [InlineData("PlaysOn", false, false)]
    [InlineData("Silent", false, true)]
    [InlineData("Paused", true, true)]
    public void BehindAnotherWindowTheGameDoesAsThePlayerChose(string chosen, bool pauses, bool mutes)
    {
        using Game game = new GameTestsBuilder().InWindow().WithSound().WithStartScene().Build();
        game.Engine.Configuration.Execute("game.Background " + chosen);
        GameTestsBuilder.Step(game, Frame);
        bool pausedBefore = game.Pauses.IsPaused;

        Push(WindowEventID.FocusLost);
        GameTestsBuilder.Step(game, Frame);
        bool paused = game.Pauses.IsPaused;
        bool muted = game.Engine.Sound!.IsMuted;
        Push(WindowEventID.FocusGained);
        GameTestsBuilder.Step(game, Frame);

        pausedBefore.Should().BeFalse();
        paused.Should().Be(pauses);
        muted.Should().Be(mutes);
        game.Pauses.IsPaused.Should().BeFalse();
        game.Engine.Sound.IsMuted.Should().BeFalse();
    }

    [Fact]
    public void TheWindowShowsThePointerAsTheGameAsksAndTakesTextWhileTheKeyboardIsTaken()
    {
        using Game game = new GameTestsBuilder().InWindow().WithInput().Build();
        Window window = game.Engine.Graphics!.Window!;
        game.Input!.Pointer.Shape = CursorShape.Hand;

        game.Input.CaptureKeyboard(true);
        GameTestsBuilder.Step(game, Frame);
        bool takes = window.TakesText;
        game.Input.CaptureKeyboard(false);
        GameTestsBuilder.Step(game, Frame);

        window.Cursor.Should().Be(CursorShape.Hand);
        takes.Should().BeTrue();
        window.TakesText.Should().BeFalse();
    }

    [Fact]
    public void TheWeatherRestsWithAPausedGameAndGoesOnWhereNoGamePlays()
    {
        using Game game = new GameTestsBuilder().InWindow().WithStartScene().Build();
        RenderScene scene = game.Graphics!.GetScene(RenderLayers.World);
        GameTestsBuilder.Step(game, Frame);
        double played = scene.Time;
        game.Pauses.Set(game.Tags.Declare("Pause.Test"), true);
        GameTestsBuilder.Step(game, Frame);
        double paused = scene.Time;
        game.Stop();
        GameTestsBuilder.Step(game, Frame);

        played.Should().BeApproximately(Frame, 0.0001);
        paused.Should().Be(played);
        scene.Time.Should().BeApproximately(played + Frame, 0.0001);
    }

    private void Push(WindowEventID id)
    {
        SdlEvent item = default;
        item.Type = (uint)EventType.Windowevent;
        item.Window.Event = (byte)id;
        _sdl.PushEvent(ref item).Should().Be(1);
    }
}
