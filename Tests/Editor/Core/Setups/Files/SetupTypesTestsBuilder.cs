using System.Text;

using Straylight.Editor.Core.Setups.Files;
using Straylight.Framework.Rules;

namespace Straylight.Editor.Core.Tests.Setups.Files;

/// <summary>
/// Builds the setup kinds of a game on the Character extension with its rules, and a keeper's setup as a game writes it: a scope,
/// feet and output on a canvas with a note, a Body machine whose walk waits on speed and a tag (one inverted), and a bow timeline
/// with a stance, a sound and an event that adds to a fact.
/// </summary>
internal sealed class SetupTypesTestsBuilder
{
    public const string Keeper = """
        {
          "skeleton": "Characters/Keeper.slskeleton",
          "scopes": ["FullBody"],
          "nodes": [
            { "type": "scope", "id": "body", "scope": "FullBody", "x": 40, "y": 80 },
            { "type": "feet", "id": "feet", "x": 260, "y": 80 },
            { "type": "output", "id": "output", "x": 480, "y": 80 }
          ],
          "links": [
            { "from": "body", "to": "feet", "input": "Pose" },
            { "from": "feet", "to": "output", "input": "Pose" }
          ],
          "comments": [ { "x": 40, "y": 20, "text": "Feet last" } ],
          "parameters": {
            "Speed": { "default": 0 }
          },
          "machines": {
            "Body": {
              "scope": "FullBody",
              "entry": "Idle",
              "states": {
                "Idle": { "plays": "Clips/Idle.slclip", "x": 10, "y": 20 },
                "Walk": { "plays": "Clips/Walk.slclip", "x": 210, "y": 20 }
              },
              "transitions": [
                { "from": "Idle", "to": "Walk", "conditions": [
                  { "type": "parameter", "parameter": "Speed", "compare": "greater", "value": 0.3 },
                  { "type": "hasTag", "tag": "Status.Drunk", "on": "instigator" } ] },
                { "from": "Walk", "to": "Idle", "conditions": [
                  { "type": "parameter", "parameter": "Speed", "compare": "greater", "value": 0.2, "invert": true } ], "heldFor": 0.1 }
              ]
            }
          },
          "timelines": {
            "Keeper.Bow": {
              "bindings": [ { "name": "Keeper", "source": "player" } ],
              "stance": { "at": { "binding": "Keeper", "place": "Reach" }, "distance": 1.5 },
              "lanes": [
                { "binding": "Keeper", "kind": "play", "scope": "FullBody",
                  "clips": [ { "type": "play", "plays": "Clips/Bow.slclip", "start": 0, "length": 1.2, "blendIn": 0.2, "blendOut": 0.3 } ] },
                { "binding": "Keeper", "kind": "sound",
                  "clips": [ { "type": "sound", "sound": "Sounds/Bow.slsound", "start": 0.25, "length": 0.5 } ] },
                { "binding": "Keeper", "kind": "events",
                  "events": [ { "name": "Bow", "time": 0.6, "effects": [ { "type": "addFact", "fact": "Keeper.Bows", "amount": 1 } ] } ] }
              ]
            }
          }
        }
        """;

    public SetupTypes Build()
    {
        SetupTags.Registry.Declare("Status.Drunk");
        SetupTags.Registry.Declare("Keeper.Bows");
        RuleTypes rules = new RuleTypes(SetupTags.Registry);
        return SetupTestTypes.Create(rules);
    }

    public static byte[] GetBytes(string text)
    {
        return Encoding.UTF8.GetBytes(text);
    }
}
