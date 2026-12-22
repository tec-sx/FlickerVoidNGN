using System;
using System.Collections.Generic;

namespace Straylight.Framework.Gameplay.Animation.Procedural;

/// <summary>One actor's jiggle simulations, a chain's made the first time a jiggle node simulates it.</summary>
internal sealed class JiggleState
{
    private readonly Dictionary<RigJiggle, JiggleChainState> _chains = new Dictionary<RigJiggle, JiggleChainState>();

    public JiggleChainState Get(RigJiggle chain, ModelPose model)
    {
        JiggleChainState? state;
        if (_chains.TryGetValue(chain, out state))
        {
            return state;
        }

        state = new JiggleChainState(chain.Joints.Length);
        ReadOnlySpan<int> parents = model.Parents;
        for (int index = 0; index < chain.Joints.Length; index++)
        {
            int joint = chain.Joints[index];
            state.Tips[index] = FindChild(parents, joint, chain.Joints);
        }

        for (int index = 0; index < chain.Joints.Length; index++)
        {
            int joint = chain.Joints[index];
            int parent = Array.IndexOf(chain.Joints, parents[joint]);
            bool hangs = parent >= 0 && state.Tips[parent] == joint;
            state.HangsFrom[index] = hangs ? parent : -1;
        }

        _chains.Add(chain, state);
        return state;
    }

    /// <summary>The joint's child in the chain, else its first child, else -1.</summary>
    private static int FindChild(ReadOnlySpan<int> parents, int joint, int[] chain)
    {
        int first = -1;
        for (int child = joint + 1; child < parents.Length; child++)
        {
            if (parents[child] != joint)
            {
                continue;
            }

            if (Array.IndexOf(chain, child) >= 0)
            {
                return child;
            }

            if (first < 0)
            {
                first = child;
            }
        }

        return first;
    }
}
