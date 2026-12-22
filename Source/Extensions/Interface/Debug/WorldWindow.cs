using Straylight.Framework;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Gameplay.Navigation;
using Straylight.Framework.Gameplay.Physics;
using Straylight.Framework.Texts;

namespace Straylight.Extensions.Interface.Debug;

/// <summary>What moves and decides in the world: the bodies and areas, the ground and the ways over it, and the state trees.</summary>
public sealed class WorldWindow : TextWindow
{
    private readonly Game _game;

    public WorldWindow(Game game)
        : base("World", "Framework")
    {
        _game = game;
    }

    protected override void Write(DebugText line)
    {
        PhysicsStatistics physics = _game.Physics.Statistics;
        line.Add("Bodies ").Add(physics.Bodies).Add(", awake ").Add(physics.Awake).Add(", shapes ").Add(physics.Shapes).Add(", joints ").Add(physics.Joints).End();
        line.Add("Areas ").Add(physics.Triggers).Add(", of them loose ").Add(physics.LooseTriggers).End();
        line.AddTime("Step", physics.StepMilliseconds).End();
        line.AddTime("Simulate", physics.SimulateMilliseconds).End();
        line.End();
        NavigationStatistics paths = _game.Navigation.Statistics;
        line.Add("Ground tiles ").Add(paths.Tiles).Add(", polygons ").Add(paths.Polygons).Add(", waiting ").Add(paths.TilesWaiting).End();
        line.Add("Movers ").Add(paths.Movers).Add(", moving ").Add(paths.Moving).Add(", waiting for a way ").Add(paths.PathsWaiting).End();
        line.Add("Perceivers ").Add(paths.Perceivers).Add(", looks ").Add(paths.Looks).End();
        line.AddTime("Paths", paths.PathMilliseconds).End();
        line.AddTime("Update", paths.UpdateMilliseconds).End();
        line.End();
        BehaviourStatistics trees = _game.Behaviour.Statistics;
        line.Add("Agents ").Add(trees.Agents).Add(", decisions ").Add(trees.Decisions).Add(", transitions ").Add(trees.Transitions).Add(", signals ").Add(trees.Signals).End();
    }
}
