using System.Numerics;
using Straylight.Engine.Managers.Input;
using Straylight.Framework.Rules;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Interface.Input.Tests;

public sealed class InputMapTests
{
    private const string Map = """
        {
          "actions": [
            { "id": "Input.Use", "bindings": [ { "button": "Left" } ] },
            { "id": "Input.Interact", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Hub", "bindings": [ { "key": "Tab" } ] },
            { "id": "Input.NextPage", "bindings": [ { "key": "E" } ] },
            { "id": "Input.Look", "bindings": [ { "mouseMovement": true } ] }
          ],
          "contexts": [
            { "id": "Input.Context.World", "actions": [ "Input.Use", "Input.Interact", "Input.Hub", "Input.Look" ] },
            { "id": "Input.Context.Hub", "actions": [ "Input.Hub", "Input.NextPage" ] }
          ],
          "world": "Input.Context.World"
        }
        """;

    private readonly InputMapTestsBuilder _builder = new InputMapTestsBuilder();

    [Fact]
    public void ReadsEveryKindOfBindingTheHoldTheContextsAndTheWorld()
    {
        InputMap map = _builder.Read(ActionManagerTestsBuilder.Map);

        _builder.Problems.Should().BeEmpty();
        map.Actions.Count.Should().Be(9);
        ActionBindings move = map.FindAction(_builder.Tag("Input.Move"))!;
        move.Bindings.Should().Equal(
            InputBinding.OfKey(Key.W, new Vector2(0, 1)),
            InputBinding.OfKey(Key.A, new Vector2(-1, 0)),
            InputBinding.OfKey(Key.S, new Vector2(0, -1)),
            InputBinding.OfKey(Key.D, new Vector2(1, 0)),
            InputBinding.OfGamepadStick(GamepadStickType.Left, Vector2.One));
        map.FindAction(_builder.Tag("Input.Look"))!.Bindings.Should().Equal(
            InputBinding.OfMouseMovement(new Vector2(0.5f, 0.25f)),
            InputBinding.OfGamepadStick(GamepadStickType.Right, new Vector2(2, 2)));
        ActionBindings skip = map.FindAction(_builder.Tag("Input.Skip"))!;
        skip.Hold.Should().Be(0.5f);
        skip.Bindings.Should().Equal(InputBinding.OfKey(Key.Space), InputBinding.OfGamepadAxis(GamepadAxis.RightTrigger, Vector2.UnitX));
        map.FindAction(_builder.Tag("Input.Use"))!.Bindings.Should().Equal(
            InputBinding.OfMouseButton(MouseButton.Left), InputBinding.OfGamepadButton(GamepadButton.South));
        map.FindAction(_builder.Tag("Input.Zoom"))!.Bindings.Should().Equal(InputBinding.OfScroll(Vector2.UnitX));
        map.Contexts.Count.Should().Be(3);
        map.FindContext(_builder.Tag("Input.Context.Cutscene"))!.Actions.Should().Equal(_builder.Tag("Input.Skip"));
        map.World.Should().Be(_builder.Tag("Input.Context.World"));
    }

    [Fact]
    public void TellsAndSkipsWhatItCannotRead()
    {
        InputMap map = _builder.Read("""
            {
              "actions": [
                { "id": "Input.Use", "bindings": [ { "key": "Hyper" }, { "button": "Left" }, { "nothing": 1 } ] },
                { "bindings": [ { "key": "E" } ] },
                { "id": "Input.Use", "bindings": [ { "key": "E" } ] }
              ],
              "contexts": [ { "id": "Input.Context.World", "actions": [ "Input.Use", "Input.Missing" ] } ]
            }
            """);

        map.Actions.Count.Should().Be(1);
        map.Actions[0].Bindings.Should().Equal(InputBinding.OfMouseButton(MouseButton.Left));
        map.Contexts[0].Actions.Should().Equal(_builder.Tag("Input.Use"));
        _builder.Problems.Should().HaveCount(5);
        _builder.Problems[0].Should().Contain("Hyper");
        _builder.Problems[4].Should().Contain("Input.Missing");
    }

    [Fact]
    public void FindsTheOtherActionAKeyDrivesWhereBothAreRead()
    {
        InputMap map = _builder.Read(Map);

        Tag inTheWorld = map.FindClash(_builder.Tag("Input.Hub"), InputBinding.OfKey(Key.E));
        Tag inTheHub = map.FindClash(_builder.Tag("Input.Hub"), InputBinding.OfKey(Key.Tab));

        inTheWorld.Should().Be(_builder.Tag("Input.Interact"), "the world reads both the hub and interacting");
        inTheHub.IsNone.Should().BeTrue("an action never clashes with itself");
    }

    [Fact]
    public void FindsNoClashWithAnActionReadOnlyWhereTheOtherIsNot()
    {
        InputMap map = _builder.Read(Map);

        Tag clash = map.FindClash(_builder.Tag("Input.Interact"), InputBinding.OfKey(Key.E));

        clash.IsNone.Should().BeTrue("the next page is read only in the hub, where interacting is not");
    }

    [Fact]
    public void FindsTheActionAMouseButtonDrivesButNeverTheMousesMovement()
    {
        InputMap map = _builder.Read(Map);

        Tag button = map.FindClash(_builder.Tag("Input.Interact"), InputBinding.OfMouseButton(MouseButton.Left));
        Tag movement = map.FindClash(_builder.Tag("Input.Interact"), InputBinding.OfMouseMovement(Vector2.One));

        button.Should().Be(_builder.Tag("Input.Use"));
        movement.IsNone.Should().BeTrue();
    }

    [Fact]
    public void WithoutAWorldEveryActionIsReadOutsideTheContexts()
    {
        InputMap map = _builder.Read(Map);
        map.World = Tag.None;

        Tag clash = map.FindClash(_builder.Tag("Input.NextPage"), InputBinding.OfKey(Key.E));

        clash.Should().Be(_builder.Tag("Input.Interact"));
    }

    [Fact]
    public void ACopyChangesApartFromTheOriginal()
    {
        InputMap map = _builder.Read(Map);

        InputMap copy = map.Copy();
        copy.Actions[1].Bindings[0] = InputBinding.OfKey(Key.F);

        map.Actions[1].Bindings[0].Should().Be(InputBinding.OfKey(Key.E));
        copy.Contexts.Count.Should().Be(2);
    }

    [Fact]
    public void ReadsHowFarAnAxisGoesBeforeItIsDown()
    {
        InputMap map = _builder.Read("""
            { "actions": [ { "id": "Input.Aim", "bindings": [ { "axis": "LeftTrigger", "travel": 0.2 }, { "axis": "RightTrigger" }, { "stick": "Left", "travel": 3 } ] } ] }
            """);

        map.Actions[0].Bindings[0].Travel.Should().Be(0.2f);
        map.Actions[0].Bindings[1].Travel.Should().Be(InputBinding.HalfTravel);
        map.Actions[0].Bindings[2].Travel.Should().Be(0.95f);
        _builder.Problems.Should().HaveCount(1);
    }

    [Fact]
    public void AWorldThatIsNoContextIsToldAndEveryActionIsRead()
    {
        InputMap map = _builder.Read(Map.Replace("\"world\": \"Input.Context.World\"", "\"world\": \"Input.Context.Wrold\"", StringComparison.Ordinal));

        map.World.IsNone.Should().BeTrue();
        _builder.Problems.Should().ContainSingle().Which.Should().Contain("Input.Context.Wrold");
    }

    [Fact]
    public void AContextGivenTwiceAndIdsThatAreNoNamesAreToldAndLeftOut()
    {
        InputMap map = _builder.Read("""
            {
              "actions": [ { "id": "Input.Use", "bindings": [ { "key": "E" } ] }, { "id": "" }, { "id": "Input..Use" } ],
              "contexts": [ { "id": "Input.Context.World", "actions": [ "Input.Use" ] }, { "id": "Input.Context.World" }, { "id": "Input.Context.Hub", "actions": [ "", "Input..Use" ] } ]
            }
            """);

        map.Actions.Should().ContainSingle();
        map.Contexts.Should().HaveCount(2);
        map.Contexts[0].Actions.Should().ContainSingle();
        map.Contexts[1].Actions.Should().BeEmpty();
        _builder.Problems.Should().Contain("Controls.slinput: Input.Context.World is a context twice, so the second is left out.");
        _builder.Problems.Should().HaveCountGreaterThanOrEqualTo(4);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("[]")]
    public void ATextThatIsNoObjectIsNoMap(string json)
    {
        _builder.TryRead(json).Should().BeNull();
        _builder.Problems.Should().ContainSingle();
    }

    [Fact]
    public void NoWrongValueThrowsHangsOrPassesUntold()
    {
        SweepResult result = Sweep.Run(ActionManagerTestsBuilder.Map, ReadCase, TimeSpan.FromSeconds(5));

        result.Cases.Should().BeGreaterThan(150);
        result.Thrown.Should().BeEmpty();
        result.Hung.Should().BeEmpty();
        result.SilentWrongKinds.Should().BeEmpty();
    }

    // A new reader for each case; the numbers it leaves are held in their ranges.
    private static bool ReadCase(SweepCase item)
    {
        InputMapTestsBuilder builder = new InputMapTestsBuilder();
        InputMap map = builder.Read(item.Json);
        foreach (ActionBindings action in map.Actions)
        {
            action.Hold.Should().BeInRange(0, InputMap.MostHold);
            foreach (InputBinding binding in action.Bindings)
            {
                binding.Value.X.Should().BeInRange(-InputMap.MostValue, InputMap.MostValue);
                binding.Value.Y.Should().BeInRange(-InputMap.MostValue, InputMap.MostValue);
            }
        }

        return builder.Problems.Count > 0;
    }
}
