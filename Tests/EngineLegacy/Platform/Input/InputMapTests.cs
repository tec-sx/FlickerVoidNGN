using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input;

using Silk.NET.Input;

namespace FlickerVoid.EngineLegacy.Platform.Tests.Input;

public sealed class InputMapTests : IDisposable
{
    private const string Map = """
        {
          "type": "inputMap",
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

    private static readonly Tag Use = new("Input.Use");
    private static readonly Tag Interact = new("Input.Interact");
    private static readonly Tag Hub = new("Input.Hub");
    private static readonly Tag NextPage = new("Input.NextPage");
    private static readonly Tag Look = new("Input.Look");

    private readonly InputMapTestsBuilder _builder = new();

    public void Dispose() => _builder.Dispose();

    [Fact]
    public void FindsTheOtherActionAKeyDrivesWhereBothAreRead()
    {
        InputMap map = _builder.Build(Map);

        Tag inTheWorld = map.FindClash(Hub, new InputBinding { Key = Key.E });
        Tag inTheHub = map.FindClash(Hub, new InputBinding { Key = Key.Tab });

        inTheWorld.Should().Be(Interact, "the world reads both the hub and interacting");
        inTheHub.Should().Be(Tag.None, "an action never clashes with itself");
    }

    [Fact]
    public void FindsNoClashWithAnActionReadOnlyWhereTheOtherIsNot()
    {
        InputMap map = _builder.Build(Map);

        Tag clash = map.FindClash(Interact, new InputBinding { Key = Key.E });

        clash.Should().Be(Tag.None, "the next page is read only in the hub, where interacting is not");
    }

    [Fact]
    public void FindsTheActionAMouseButtonDrivesButNeverTheMousesMovement()
    {
        InputMap map = _builder.Build(Map);

        Tag button = map.FindClash(Interact, new InputBinding { Button = MouseButton.Left });
        Tag movement = map.FindClash(Interact, new InputBinding { MouseMovement = true });

        button.Should().Be(Use);
        movement.Should().Be(Tag.None);
    }

    [Fact]
    public void WithoutAWorldEveryActionIsReadOutsideTheContexts()
    {
        InputMap map = _builder.Build(Map);
        map.World = Tag.None;

        Tag clash = map.FindClash(NextPage, new InputBinding { Key = Key.E });

        clash.Should().Be(Interact);
    }

    [Fact]
    public void FindsAnActionByItsId()
    {
        InputMap map = _builder.Build(Map);

        InputActionDefinition? look = map.FindAction(Look);
        InputActionDefinition? missing = map.FindAction(new Tag("Input.Missing"));

        look!.Bindings.Should().ContainSingle().Which.MouseMovement.Should().BeTrue();
        missing.Should().BeNull();
    }
}
