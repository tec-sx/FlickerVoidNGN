using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Presentation.Music;

/// <summary>
/// Reads a <c>.slmusic</c> file: <c>{ "tempo": 96, "beatsPerBar": 4, "phraseBars": 4, "bus": "music", "gain": 1, "tempoFromBelow":
/// false, "layers": [ ... ], "cues": [ ... ], "markers": [ ... ], "shots": [ ... ] }</c>. A layer is <c>{ "name", "clips": [ { "sound",
/// "bar", "bars" } ], "fills": [ { "cue", "kind": "in", "sound" } ], "tempo", "gain", "bus", "triggers": [ tags ], "when": conditions,
/// "fadeIn", "fadeOut", "scatter": { "sounds", "order", "seed", "everyMin", "everyMax", "near", "far" } }</c>; a cue <c>{ "name": tag,
/// "bar", "bars", "leave": "bar", "enter": "start" }</c>; a marker <c>{ "name": tag, "bar", "layer" }</c>; a shot <c>{ "name": tag,
/// "sound", "blocks": [ bars ], "gain", "bus" }</c>. What can't be read is a problem of the file.
/// </summary>
public static class MusicReading
{
    /// <summary>The fastest tempo read, in beats a minute: anything faster is taken as this.</summary>
    public const float MaxTempo = 960;

    public static MusicArrangement Read(JsonElement root, string path, TagRegistry tags, RuleTypes rules, List<string> problems)
    {
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        MusicArrangement arrangement = new MusicArrangement();
        arrangement.Path = path;
        arrangement.BeatsPerMinute = fields.Number("tempo"u8, 120, 0, MaxTempo);
        arrangement.BeatsPerBar = fields.Int("beatsPerBar"u8, 4, 1, 16);
        arrangement.PhraseBars = fields.Int("phraseBars"u8, 4, 1, 64);
        arrangement.TempoFromBelow = fields.Switch("tempoFromBelow"u8, false);
        arrangement.Gain = fields.Number("gain"u8, 1);
        AudioBusType bus;
        if (!AudioReading.TryReadBus(fields, "bus"u8, AudioBusType.Music, out bus))
        {
            problems.Add(path + ": its bus is none of music, ambience, effects, dialogue and interface.");
        }

        arrangement.Bus = bus;
        JsonElement list;
        if (fields.TryGetList("layers"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader layerFields = fields.Over(item, path + "'s layer");
                MusicLayer layer = ReadLayer(layerFields, path, tags, rules, problems);
                arrangement.Layers.Add(layer);
            }
        }

        if (fields.TryGetList("cues"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader cueFields = fields.Over(item, path + "'s cue");
                Tag name = cueFields.Tag("name"u8, tags);
                if (name.IsNone)
                {
                    problems.Add(path + ": a cue has no name, so it is left out.");
                    continue;
                }

                double bar = cueFields.Double("bar"u8, 1);
                double bars = cueFields.Double("bars"u8, 4);
                MusicCue cue = new MusicCue(name, bar, bars);
                cue.Leave = ReadLeave(cueFields, path, problems);
                cue.Enter = MusicCueEnterType.Start;
                string enter = cueFields.Text("enter"u8, "start");
                if (string.Equals(enter, "samePosition", StringComparison.OrdinalIgnoreCase))
                {
                    cue.Enter = MusicCueEnterType.SamePosition;
                }

                arrangement.Cues.Add(cue);
            }
        }

        if (fields.TryGetList("markers"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader markerFields = fields.Over(item, path + "'s marker");
                Tag name = markerFields.Tag("name"u8, tags);
                if (name.IsNone)
                {
                    problems.Add(path + ": a marker has no name, so it is left out.");
                    continue;
                }

                string layer = markerFields.Text("layer"u8, "");
                double bar = markerFields.Double("bar"u8, 1);
                MusicMarker marker = new MusicMarker(name, bar, layer);
                arrangement.Markers.Add(marker);
            }
        }

        if (fields.TryGetList("shots"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader shotFields = fields.Over(item, path + "'s shot");
                MusicShot? shot = ReadShot(shotFields, path, tags, problems);
                if (shot is not null)
                {
                    arrangement.Shots.Add(shot);
                }
            }
        }

        return arrangement;
    }

    private static MusicLayer ReadLayer(FieldReader fields, string path, TagRegistry tags, RuleTypes rules, List<string> problems)
    {
        string name = fields.Text("name"u8, "");
        MusicLayer layer = new MusicLayer(name);
        JsonElement list;
        if (fields.TryGetList("clips"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader clipFields = fields.Over(item, path + "'s clip");
                string sound = clipFields.Text("sound"u8, "");
                double bar = clipFields.Double("bar"u8, 1);
                double bars = clipFields.Double("bars"u8, 4);
                MusicClip clip = new MusicClip(sound, bar, bars);
                layer.Clips.Add(clip);
            }
        }

        if (fields.TryGetList("fills"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                FieldReader fillFields = fields.Over(item, path + "'s fill");
                MusicFillKindType kind = MusicFillKindType.In;
                string kindName = fillFields.Text("kind"u8, "in");
                if (string.Equals(kindName, "out", StringComparison.OrdinalIgnoreCase))
                {
                    kind = MusicFillKindType.Out;
                }

                Tag cue = fillFields.Tag("cue"u8, tags);
                string sound = fillFields.Text("sound"u8, "");
                MusicFill fill = new MusicFill(cue, kind, sound);
                layer.Fills.Add(fill);
            }
        }

        layer.Tempo = fields.Number("tempo"u8, 0, 0, MaxTempo);
        layer.Gain = fields.Number("gain"u8, 1);
        layer.FadeIn = fields.Number("fadeIn"u8, 0, 0, 600);
        layer.FadeOut = fields.Number("fadeOut"u8, 0, 0, 600);
        layer.Bus = ReadOwnBus(fields, path, problems);
        fields.Tags("triggers"u8, tags, layer.Triggers);
        JsonElement when;
        if (fields.TryGet("when"u8, out when))
        {
            try
            {
                layer.When = rules.ReadConditions(when);
            }
            catch (Exception exception) when (exception is JsonException || exception is InvalidOperationException || exception is KeyNotFoundException)
            {
                problems.Add(path + ": the layer " + layer.Name + "'s conditions can't be read, so it plays without them: " + exception.Message);
            }
        }

        FieldReader scatter = fields.Inside("scatter"u8);
        if (scatter.IsObject)
        {
            layer.Scatters = true;
            scatter.Texts("sounds"u8, layer.ScatterSounds);
            layer.ScatterOrder = ReadOrder(scatter, path, problems);
            layer.ScatterSeed = scatter.Int("seed"u8, 0);
            layer.EveryMin = scatter.Number("everyMin"u8, 10, 0, 3600);
            layer.EveryMax = scatter.Number("everyMax"u8, 30, 0, 3600);
            layer.NearDistance = scatter.Number("near"u8, 5);
            layer.FarDistance = scatter.Number("far"u8, 15);
        }

        return layer;
    }

    private static MusicShot? ReadShot(FieldReader fields, string path, TagRegistry tags, List<string> problems)
    {
        Tag name = fields.Tag("name"u8, tags);
        if (name.IsNone)
        {
            problems.Add(path + ": a shot has no name, so it is left out.");
            return null;
        }

        string sound = fields.Text("sound"u8, "");
        MusicShot shot = new MusicShot(name, sound);
        shot.Gain = fields.Number("gain"u8, 1);
        shot.Bus = ReadOwnBus(fields, path, problems);
        JsonElement blocks;
        if (fields.TryGetList("blocks"u8, out blocks))
        {
            foreach (JsonElement block in blocks.EnumerateArray())
            {
                if (block.ValueKind == JsonValueKind.Number)
                {
                    shot.Blocks.Add(block.GetDouble());
                }
            }
        }

        return shot;
    }

    private static AudioBusType? ReadOwnBus(FieldReader fields, string path, List<string> problems)
    {
        string name = fields.Text("bus"u8, "");
        if (name.Length == 0)
        {
            return null;
        }

        AudioBusType bus;
        if (!AudioReading.TryReadBus(fields, "bus"u8, AudioBusType.Music, out bus))
        {
            problems.Add(path + ": a bus is none of music, ambience, effects, dialogue and interface, so the arrangement's is taken.");
            return null;
        }

        return bus;
    }

    private static MusicCueLeaveType ReadLeave(FieldReader fields, string path, List<string> problems)
    {
        string leave = fields.Text("leave"u8, "bar");
        if (string.Equals(leave, "phrase", StringComparison.OrdinalIgnoreCase))
        {
            return MusicCueLeaveType.Phrase;
        }

        if (string.Equals(leave, "end", StringComparison.OrdinalIgnoreCase))
        {
            return MusicCueLeaveType.End;
        }

        if (!string.Equals(leave, "bar", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(path + ": a cue leaves on " + leave + ", none of bar, phrase and end, so it leaves on the bar.");
        }

        return MusicCueLeaveType.Bar;
    }

    private static MusicScatterOrderType ReadOrder(FieldReader fields, string path, List<string> problems)
    {
        string order = fields.Text("order"u8, "random");
        if (string.Equals(order, "forward", StringComparison.OrdinalIgnoreCase))
        {
            return MusicScatterOrderType.Forward;
        }

        if (string.Equals(order, "backward", StringComparison.OrdinalIgnoreCase))
        {
            return MusicScatterOrderType.Backward;
        }

        if (string.Equals(order, "pingPong", StringComparison.OrdinalIgnoreCase))
        {
            return MusicScatterOrderType.PingPong;
        }

        if (!string.Equals(order, "random", StringComparison.OrdinalIgnoreCase))
        {
            problems.Add(path + ": a scatter's order " + order + " is none of random, forward, backward and pingPong, so it is random.");
        }

        return MusicScatterOrderType.Random;
    }
}
