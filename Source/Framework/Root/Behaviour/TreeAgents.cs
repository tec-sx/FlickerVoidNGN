namespace Straylight.Framework.Behaviour;

/// <summary>A tree the manager runs, with the agents in each of its states.</summary>
internal sealed class TreeAgents
{
    public readonly StateTree Tree;
    public readonly StateAgents[] States;

    /// <summary>Whether it was told of that a state of it ends at once with no way on.</summary>
    public bool LoopTold;

    public TreeAgents(StateTree tree, int slot)
    {
        Tree = tree;
        States = new StateAgents[tree.Count];
        for (int state = 0; state < tree.Count; state++)
        {
            int tasks = tree.GetTasks(state).Length;
            States[state] = new StateAgents(slot, state, tree.Depths[state], tasks);
        }
    }
}
