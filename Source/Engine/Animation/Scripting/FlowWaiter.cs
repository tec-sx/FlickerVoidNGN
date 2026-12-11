using FlickerVoid.Engine.Flow.Graphs;

namespace FlickerVoid.Engine.Animation.Scripting;

/// <summary>Who waits on a timeline: a node of a run, so its wait ends when the node stops being active.</summary>
internal readonly record struct FlowWaiter(FlowRun Run, FlowNode Node);
