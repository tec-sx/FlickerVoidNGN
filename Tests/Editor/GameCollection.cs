namespace Straylight.Editor.Tests;

/// <summary>The tests that make a game, run one at a time: NoesisGUI, which every game starts, is not safe to start on two threads at once.</summary>
[CollectionDefinition(Name)]
public sealed class GameCollection
{
    public const string Name = "Game";
}
