using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Rules;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Framework.Gameplay.Animation.Tests;

/// <summary>What every animation file holds to: a wrong value and a name nothing reads are problems of the file.</summary>
public sealed class AnimationFileSweepTests
{
    private const string Actor = """
        { "$format": 1, "skeleton": "Body.slskeleton", "setup": "Body.slanim", "motions": [ "Walk.slmotions" ],
          "parts": { "Body": { "kind": "skin", "mesh": "Body.glb", "hides": [ "Torso" ] } },
          "sockets": { "Hand": { "joint": "hand_l", "rotation": [0, 0, 0, 1] } },
          "ik": { "limbs": { "Arm": { "root": "upperarm_l", "end": "hand_l", "solver": "twoBone" } }, "look": { "yaw": 80, "pitch": 45, "joints": { "head": 1 } } },
          "skinning": { "method": "linear", "maxWeights": 4 } }
        """;

    private const string Setup = """
        { "nodes": [ { "type": "clip", "id": "Walk", "x": 1, "y": 2, "clip": "Walk.slclip" } ],
          "links": [ { "from": "Walk", "to": "output", "input": "pose" } ],
          "parameters": { "Speed": { "default": 1 } },
          "machines": { "Body": { "entry": "Idle", "states": { "Idle": { "motion": "Idle", "plays": "Walk", "blendIn": 0.2, "x": 1, "y": 2 } },
            "transitions": [ { "from": "Idle", "to": "Idle", "blend": 0.2, "conditions": [ { "type": "parameter", "parameter": "Speed", "compare": "greater", "value": 1 },
              { "type": "hasTag", "tag": "Status.Drunk", "on": "target" } ] } ] } } }
        """;

    [Fact]
    public void NoWrongValueInAnActorPassesUntold()
    {
        SweepResult result = Sweep.Run(Actor, ReadsWithAWord<ActorFile>, TimeSpan.FromSeconds(5));

        Check(result);
    }

    [Fact]
    public void NoWrongValueInASetupPassesUntold()
    {
        SweepResult result = Sweep.Run(Setup, ReadsWithAWord<PoseGraphFile>, TimeSpan.FromSeconds(5));

        Check(result);
    }

    // A part, a socket, a limb, a joint, a parameter, a machine and a state have any name.
    private static void Check(SweepResult result)
    {
        result.Thrown.Should().BeEmpty(result.ToString());
        result.Hung.Should().BeEmpty(result.ToString());
        result.SilentWrongKinds.Where(item => !IsNamedFreely(item)).Should().BeEmpty(result.ToString());
    }

    private static bool IsNamedFreely(string item)
    {
        return item.EndsWith(Sweep.Misspelled + " (silent)", StringComparison.Ordinal)
            && System.Text.RegularExpressions.Regex.IsMatch(item, @"\.?(parts|sockets|limbs|look\.joints|parameters|machines|states)\.[A-Za-z]+ = ");
    }

    private static bool ReadsWithAWord<T>(SweepCase item) where T : class, IAnimationData, new()
    {
        TagRegistry tags = new TagRegistry();
        tags.Declare("Status.Drunk");
        AnimationReader reader = AnimationTestFiles.CreateReader(tags);
        using MemoryStream stream = AnimationTestFiles.ToStream(item.Json);
        reader.ReadFile<T>(stream);
        return reader.Problems.Count > 0;
    }
}
