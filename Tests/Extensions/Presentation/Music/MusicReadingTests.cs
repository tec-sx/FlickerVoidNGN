using System;
using Straylight.Extensions.Presentation.Music.Arrangement;
using Straylight.Framework.Tests.Sweeps;

namespace Straylight.Extensions.Presentation.Music.Tests;

public sealed class MusicReadingTests
{
    private const string Music = """
        {
          "tempo": 480, "beatsPerBar": 4, "phraseBars": 2, "bus": "music", "gain": 1, "tempoFromBelow": false,
          "layers": [ {
            "name": "Drums", "clips": [ { "sound": "Bass.wav", "bar": 1, "bars": 1 } ],
            "fills": [ { "cue": "Music.Street", "kind": "in", "sound": "Bass.wav" } ],
            "tempo": 240, "gain": 1, "bus": "ambience", "triggers": [ "Music.Street" ], "when": [ { "type": "fact", "fact": "Status.Drunk" } ],
            "fadeIn": 0.1, "fadeOut": 0.1,
            "scatter": { "sounds": [ "Bark.slsound" ], "order": "forward", "seed": 1, "everyMin": 0.1, "everyMax": 0.2, "near": 1, "far": 2 } },
            { "name": "Bass", "tempo": 240, "gain": 1, "clips": [ { "sound": "Bass.wav", "bar": 1, "bars": 1 } ] } ],
          "cues": [ { "name": "Music.Street", "bar": 1, "bars": 1, "leave": "bar", "enter": "start" } ],
          "markers": [ { "name": "Music.Mark", "bar": 1, "layer": "Bass" } ],
          "shots": [ { "name": "Music.Shot", "sound": "Bass.wav", "blocks": [ 1 ], "gain": 1, "bus": "effects" } ]
        }
        """;

    [Fact]
    public void NoWrongValueThrowsHangsOrIsHeardAsNoNumber()
    {
        SweepResult result = Sweep.Run(Music, PlayCase, TimeSpan.FromSeconds(8));

        result.Cases.Should().BeGreaterThan(500);
        result.Thrown.Should().BeEmpty();
        result.Hung.Should().BeEmpty();
        result.SilentWrongKinds.Should().BeEmpty();
    }

    private static bool PlayCase(SweepCase item)
    {
        using MusicExtensionTestsBuilder builder = new MusicExtensionTestsBuilder();
        builder.WithBars("Bass", 0.1f);
        builder.WithFile("Street.slmusic", item.Json);
        builder.Build();
        MusicArrangement? music = builder.Library.Find("Street.slmusic");
        if (music is not null)
        {
            builder.Music.Ask(builder.Game.Tags.Declare("Music.Street"));
            builder.Music.Play(music);
            builder.Music.Trigger(builder.Game.Tags.Declare("Music.Shot"));
            builder.PlayFor(30000);
            for (long frame = 0; frame < builder.Position; frame++)
            {
                float heard = builder.HeardAt(frame);
                if (!float.IsFinite(heard))
                {
                    throw new InvalidOperationException("The sound is not finite.");
                }
            }
        }

        return builder.CountWarnings() > 0;
    }
}
