using FlickerVoid.EngineLegacy.Flow.Graphs;
using FlickerVoid.EngineLegacy.Flow.Nodes;
using FlickerVoid.EngineLegacy.Flow.Scenes;
using FlickerVoid.EngineLegacy.Flow.Serialization;
using FlickerVoid.EngineLegacy.Gameplay.Conditions;
using FlickerVoid.EngineLegacy.Runtime.Loop;

namespace FlickerVoid.EngineLegacy.Flow;

/// <summary>Adds flow graphs to a game: the core nodes and the <c>travel</c> node and effect as data types, and the <c>flow</c> schema.</summary>
public static class FlowGameExtensions
{
    public static void AddFlow(this Game game)
    {
        game.Data.AddResolver(FlowJsonContext.Default);
        game.Data.RegisterDerived<FlowNode, StartNode>("start");
        game.Data.RegisterDerived<FlowNode, FinishNode>("finish");
        game.Data.RegisterDerived<FlowNode, BranchNode>("branch");
        game.Data.RegisterDerived<FlowNode, ApplyEffectsNode>("applyEffects");
        game.Data.RegisterDerived<FlowNode, WaitForConditionsNode>("waitForConditions");
        game.Data.RegisterDerived<FlowNode, TravelNode>("travel");
        game.Data.RegisterDerived<Effect, TravelEffect>("travel");
        game.Schemas.AddFile("flow", FlowGraph.Extension, () => game.Data.Options.GetTypeInfo(typeof(FlowGraph)));
    }
}
