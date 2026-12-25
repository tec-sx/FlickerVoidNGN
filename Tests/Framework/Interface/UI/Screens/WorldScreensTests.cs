using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Framework.Entities;
using Straylight.Framework.UI.Screens;

namespace Straylight.Framework.UI.Tests.Screens;

/// <summary>A view on a surface in the world lives while it is seen, and the pointer reaches it where it stands.</summary>
public sealed class WorldScreensTests : IDisposable
{
    // The button on the terminal: 2 by 1 m at the picture's middle, 0.4 m from its right edge and 0.2 from its bottom.
    private const float ButtonX = 640 + (0.6f * 72);
    private const float ButtonY = 360 + (0.3f * 72);

    private readonly WorldScreensTestsBuilder _yard = new WorldScreensTestsBuilder();

    public void Dispose()
    {
        _yard.Dispose();
    }

    [Fact]
    public void AScreenOfASceneIsLaidOutByItsSizeAndDensity()
    {
        _yard.Build();

        _yard.Screens.Count.Should().Be(1);
        _yard.Screen.Views.Size.Should().Be(new Vector2(200, 100));
        _yard.Screen.Entity.Should().Be(_yard.Terminal);
        _yard.Screen.Views.List.ShapeCount.Should().Be(3);
        _yard.Game.UI.Statistics.Screens.Should().Be(1);
    }

    [Fact]
    public void APressOnItIsItsOwnAndNotTheWorlds()
    {
        _yard.Build();

        _yard.Game.Point(ButtonX, ButtonY);
        _yard.Game.Press(MouseButton.Left);
        _yard.Game.Frame();
        bool isWorlds = _yard.Game.Game.Input!.WasPressed(_yard.Game.Tag("Input.Use"));
        _yard.Game.Release(MouseButton.Left);
        _yard.Game.Frame();

        _yard.Bell.Rings.Should().Be(1);
        isWorlds.Should().BeFalse();
        _yard.Screens.Over.Should().Be(_yard.Screen);
        _yard.Game.Game.Input.Pointer.IsOverInterface.Should().BeTrue();

        _yard.Game.Click(100, 100);
        _yard.Bell.Rings.Should().Be(1);
        _yard.Screens.Over.Should().BeNull();
        _yard.Game.Game.Input.Pointer.IsOverInterface.Should().BeFalse();
    }

    [Fact]
    public void APressReachesItHoweverItIsTurnedButNotFromBehind()
    {
        _yard.Build();
        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(0, 1, 0), 60);
        _yard.Game.Frame();

        // Turned by 60 degrees its width is seen half as wide.
        _yard.Game.Click(640 + (0.6f * 72 * 0.5f) + (0.25f * 72 * 0.866f), ButtonY);
        _yard.Bell.Rings.Should().Be(1);

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(0, 1, 0), 180);
        _yard.Game.Frame();
        _yard.Game.Click(640 - (0.6f * 72), ButtonY);
        _yard.Bell.Rings.Should().Be(1);
    }

    [Theory]
    [InlineData("", 26, 1)]
    [InlineData("", 56, 0)]
    [InlineData(", \"laid\": 0.4", 26, 0)]
    [InlineData(", \"laid\": 0.4", 56, 1)]
    public void APressLandsWhereItIsSeen(string laid, float right, int rings)
    {
        // Laid it lies on the case's face, 15 cm before its middle, which at a slant is seen farther to the right.
        _yard.WithScreen("""{ "view": "Terminal.slview", "size": [2, 1], "density": 100, "pointer": true""" + laid + " }").Turned(60).Build();

        _yard.Game.Click(640 + right, ButtonY);

        _yard.Bell.Rings.Should().Be(rings);
    }

    [Fact]
    public void LaidOnWhatHasNoBodyItIsPressedAtItsMiddle()
    {
        _yard.With("""{ "id": "0000000000000006", "name": "Air", "transform": { "position": [4, 1, 0] }, "screen": { "view": "Terminal.slview", "size": [2, 1], "density": 100, "laid": 0.4, "pointer": true } }""").Build();
        TerminalModel bell = new TerminalModel();
        _yard.Screens.Get(_yard.Game.Find("0000000000000006"))!.Model = bell;
        _yard.Game.Frame();

        _yard.Game.Click(ButtonX + (4 * 72), ButtonY);

        bell.Rings.Should().Be(1);
    }

    [Theory]
    [InlineData(2, false, 0)]
    [InlineData(-2, false, 1)]
    [InlineData(2, true, 0)]
    [InlineData(-2, true, 1)]
    public void WhatStandsBeforeItKeepsThePointerFromIt(float depth, bool laid, int rings)
    {
        if (laid)
        {
            _yard.WithScreen("""{ "view": "Terminal.slview", "size": [2, 1], "density": 100, "laid": 0.4, "pointer": true }""");
        }

        _yard.With($$"""{ "id": "0000000000000006", "name": "Crate", "transform": { "position": [0.6, 0.7, {{depth}}] }, "rigidBody": { "shape": { "box": [0.3, 0.3, 0.3] } } }""").Build();

        _yard.Game.Click(ButtonX, ButtonY);

        _yard.Bell.Rings.Should().Be(rings);
    }

    [Fact]
    public void ThePointerPassesWhatCarriesTheTagItPasses()
    {
        _yard.With("""{ "id": "0000000000000006", "name": "Wall", "tags": ["Pointer.Through"], "transform": { "position": [0.6, 0.7, 2] }, "rigidBody": { "shape": { "box": [0.3, 0.3, 0.3] } } }""");
        _yard.Game.WithTag("Pointer.Through");
        _yard.Build();
        _yard.Game.Game.Input!.Pointer.Through = _yard.Game.Tag("Pointer.Through");

        _yard.Game.Click(ButtonX, ButtonY);

        _yard.Bell.Rings.Should().Be(1);
    }

    [Fact]
    public void TheInterfaceOverThePictureComesFirst()
    {
        _yard.Build();
        ButtonsModel over = new ButtonsModel();
        _yard.Game.Show(over);
        _yard.Game.Frame();

        _yard.Game.Click(ButtonX, ButtonY);

        _yard.Bell.Rings.Should().Be(0);
    }

    [Fact]
    public void AFieldOnItIsWrittenInUntilAPressElsewhereOrThePlayerIsAway()
    {
        const float FieldY = 360 - (0.3f * 72);
        _yard.Build();
        _yard.Game.Click(ButtonX, FieldY);
        Write("45");
        _yard.Bell.Code.Should().Be("45");

        _yard.Game.Click(100, 100);
        Write("1");
        _yard.Bell.Code.Should().Be("45");
        _yard.Game.Game.Input!.KeyboardCaptured.Should().BeFalse();

        _yard.Game.Click(ButtonX, FieldY);
        Write("1");
        _yard.Screen.TakesPointer = false;
        Write("2");
        _yard.Bell.Code.Should().Be("451");
        _yard.Game.Game.Input.KeyboardCaptured.Should().BeFalse();

        void Write(string letters)
        {
            foreach (char letter in letters)
            {
                _yard.Game.Game.Engine.Input!.Events.Add(InputEvent.TextTyped(letter));
            }

            _yard.Game.Frame();
        }
    }

    [Fact]
    public void OneThatTakesNoPointerIsOnlyToLookAt()
    {
        _yard.Build();
        _yard.Screen.TakesPointer = false;

        _yard.Game.Click(ButtonX, ButtonY);

        _yard.Bell.Rings.Should().Be(0);
        _yard.Game.Game.Input!.Pointer.IsOverInterface.Should().BeFalse();
        _yard.Screen.Views.Accept().Should().BeFalse("nothing in it holds the focus");
    }

    [Fact]
    public void ItIsBroughtUpToDateWhileTheCameraSeesItsFront()
    {
        _yard.Build();
        _yard.Screens.Updated.Should().Be(1);

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(20, 1, 0));
        _yard.Game.Run(0.05f);
        _yard.Screens.Updated.Should().Be(0);

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(9.5f, 1, 0));
        _yard.Game.Run(0.05f);
        _yard.Screens.Updated.Should().Be(1, "a part of it is in the picture");

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(0, 1, 0), 180);
        _yard.Game.Run(0.05f);
        _yard.Screens.Updated.Should().Be(0);
    }

    [Fact]
    public void LaidItIsBroughtUpToDateFromBehindTooAsItMayLieRoundACorner()
    {
        _yard.WithScreen("""{ "view": "Terminal.slview", "size": [2, 1], "density": 100, "laid": 0.4 }""").Build();

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(0, 1, 0), 120);
        _yard.Game.Run(0.05f);
        _yard.Screens.Updated.Should().Be(1);

        _yard.Move(WorldScreensTestsBuilder.CaseId, new Vector3(20, 1, 0));
        _yard.Game.Run(0.05f);
        _yard.Screens.Updated.Should().Be(0);
    }

    [Fact]
    public void ItGoesWithItsEntity()
    {
        _yard.Build();
        _yard.Game.Point(ButtonX, ButtonY);
        _yard.Game.Frame();

        _yard.Game.Game.Entities.Destroy(_yard.Terminal);
        _yard.Game.Run(0.05f);

        _yard.Screens.Count.Should().Be(0);
        _yard.Screens.Over.Should().BeNull();
        _yard.Game.Game.Input!.Pointer.IsOverInterface.Should().BeFalse();
    }

    [Theory]
    [InlineData("""{ "view": "Terminal.slview" }""", "*a width and a height*")]
    [InlineData("""{ "view": "Terminal.slview", "size": [30, 1] }""", "*6000 by 200 pixels*less density*")]
    public void OneThatCanNotBeIsToldWithTheScene(string screen, string problem)
    {
        _yard.Game.ExpectingProblems();
        _yard.WithScreen(screen).Build();

        _yard.Screens.Count.Should().Be(0);
        _yard.Game.Warnings().Should().Match(problem);
    }

    [Fact]
    public void AFrameWithAScreenAllocatesNothing()
    {
        _yard.Build();
        _yard.Game.Point(ButtonX, ButtonY);
        _yard.Game.Run(1);

        long allocated = Allocations.Least(() =>
        {
            for (int i = 0; i < 30; i++)
            {
                _yard.Screens.MovePointer(new Vector2(ButtonX - (i % 2), ButtonY), false);
                _yard.Screens.Update(0.02f);
            }
        });

        allocated.Should().Be(0);
    }
}
