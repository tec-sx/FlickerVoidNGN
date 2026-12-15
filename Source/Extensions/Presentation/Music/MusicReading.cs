using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Engine.Managers.Sound;
using Straylight.Framework.Presentation.Audio;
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
internal static class MusicReading
{
    /// <summary>The fastest tempo read, in beats a minute: anything faster is taken as this.</summary>
    public const float MaxTempo = 960;

    public static MusicArrangement Read(JsonElement root, string path, TagRegistry tags, RuleTypes rules, List<string> problems)
    {
        MusicArrangement arrangement = new MusicArrangement();
        arrangement.Path = path;
        arrangement.BeatsPerMinute = Math.Clamp(AudioReading.ReadNumber(root, "tempo"u8, 120), 0, MaxTempo);
        arrangement.BeatsPerBar = Math.Clamp(AudioReading.ReadInt(root, "beatsPerBar"u8, 4), 1, 16);
        arrangement.PhraseBars = Math.Clamp(AudioReading.ReadInt(root, "phraseBars"u8, 4), 1, 64);
        arrangement.TempoFromBelow = AudioReading.ReadSwitch(root, "tempoFromBelow"u8, false);
        arrangement.Gain = AudioReading.ReadNumber(root, "gain"u8, 1);
        AudioBusType bus;
        if (!AudioReading.TryReadBus(root, "bus"u8, AudioBusType.Music, out bus))
        {
            problems.Add(path + ": its bus is none of music, ambience, effects, dialogue and interface.");
        }

        arrangement.Bus = bus;
        JsonElement list;
        if (AudioReading.IsArray(root, "layers"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                arrangement.Layers.Add(ReadLayer(item, path, tags, rules, problems));
            }
        }

        if (AudioReading.IsArray(root, "cues"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                Tag name = AudioReading.ReadTag(item, "name"u8, tags);
                if (name.IsNone)
                {
                    problems.Add(path + ": a cue has no name, so it is left out.");
                    continue;
                }

                MusicCue cue = new MusicCue(name, AudioReading.ReadDouble(item, "bar"u8, 1), AudioReading.ReadDouble(item, "bars"u8, 4));
                cue.Leave = ReadLeave(item, path, problems);
                cue.Enter = MusicCueEnterType.Start;
                if (string.Equals(AudioReading.ReadText(item, "enter"u8, "start"), "samePosition", StringComparison.OrdinalIgnoreCase))
                {
                    cue.Enter = MusicCueEnterType.SamePosition;
                }

                arrangement.Cues.Add(cue);
            }
        }

        if (AudioReading.IsArray(root, "markers"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                Tag name = AudioReading.ReadTag(item, "name"u8, tags);
                if (name.IsNone)
                {
                    problems.Add(path + ": a marker has no name, so it is left out.");
                    continue;
                }

                string layer = AudioReading.ReadText(item, "layer"u8, "");
                arrangement.Markers.Add(new MusicMarker(name, AudioReading.ReadDouble(item, "bar"u8, 1), layer));
            }
        }

        if (AudioReading.IsArray(root, "shots"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                MusicShot? shot = ReadShot(item, path, tags, problems);
                if (shot is not null)
                {
                    arrangement.Shots.Add(shot);
                }
            }
        }

        return arrangement;
    }

    private static MusicLayer ReadLayer(JsonElement data, string path, TagRegistry tags, RuleTypes rules, List<string> problems)
    {
        MusicLayer layer = new MusicLayer(AudioReading.ReadText(data, "name"u8, ""));
        JsonElement list;
        if (AudioReading.IsArray(data, "clips"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                string sound = AudioReading.ReadText(item, "sound"u8, "");
                layer.Clips.Add(new MusicClip(sound, AudioReading.ReadDouble(item, "bar"u8, 1), AudioReading.ReadDouble(item, "bars"u8, 4)));
            }
        }

        if (AudioReading.IsArray(data, "fills"u8, out list))
        {
            foreach (JsonElement item in list.EnumerateArray())
            {
                MusicFillKindType kind = MusicFillKindType.In;
                if (string.Equals(AudioReading.ReadText(item, "kind"u8, "in"), "out", StringComparison.OrdinalIgnoreCase))
                {
                    kind = MusicFillKindType.Out;
                }

                Tag cue = AudioReading.ReadTag(item, "cue"u8, tags);
                layer.Fills.Add(new MusicFill(cue, kind, AudioReading.ReadText(item, "sound"u8, "")));
            }
        }

        layer.Tempo = Math.Clamp(AudioReading.ReadNumber(data, "tempo"u8, 0), 0, MaxTempo);
        layer.Gain = AudioReading.ReadNumber(data, "gain"u8, 1);
        layer.FadeIn = Math.Clamp(AudioReading.ReadNumber(data, "fadeIn"u8, 0), 0, 600);
        layer.FadeOut = Math.Clamp(AudioReading.ReadNumber(data, "fadeOut"u8, 0), 0, 600);
        layer.Bus = ReadOwnBus(data, path, problems);
        AudioReading.ReadTags(data, "triggers"u8, tags, layer.Triggers);
        JsonElement when;
        if (data.TryGetProperty("when"u8, out when) && when.ValueKind != JsonValueKind.Null)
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

        JsonElement scatter;
        if (data.TryGetProperty("scatter"u8, out scatter) && scatter.ValueKind == JsonValueKind.Object)
        {
            layer.Scatters = true;
            AudioReading.ReadTexts(scatter, "sounds"u8, layer.ScatterSounds);
            layer.ScatterOrder = ReadOrder(scatter, path, problems);
            layer.ScatterSeed = AudioReading.ReadInt(scatter, "seed"u8, 0);
            layer.EveryMin = Math.Clamp(AudioReading.ReadNumber(scatter, "everyMin"u8, 10), 0, 3600);
            layer.EveryMax = Math.Clamp(AudioReading.ReadNumber(scatter, "everyMax"u8, 30), 0, 3600);
            layer.NearDistance = AudioReading.ReadNumber(scatter, "near"u8, 5);
            layer.FarDistance = AudioReading.ReadNumber(scatter, "far"u8, 15);
        }

        return layer;
    }

    private static MusicShot? ReadShot(JsonElement data, string path, TagRegistry tags, List<string> problems)
    {
        Tag name = AudioReading.ReadTag(data, "name"u8, tags);
        if (name.IsNone)
        {
            problems.Add(path + ": a shot has no name, so it is left out.");
            return null;
        }

        MusicShot shot = new MusicShot(name, AudioReading.ReadText(data, "sound"u8, ""));
        shot.Gain = AudioReading.ReadNumber(data, "gain"u8, 1);
        shot.Bus = ReadOwnBus(data, path, problems);
        JsonElement blocks;
        if (AudioReading.IsArray(data, "blocks"u8, out blocks))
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

    private static AudioBusType? ReadOwnBus(JsonElement data, string path, List<string> problems)
    {
        if (AudioReading.ReadText(data, "bus"u8, "").Length == 0)
        {
            return null;
        }

        AudioBusType bus;
        if (!AudioReading.TryReadBus(data, "bus"u8, AudioBusType.Music, out bus))
        {
            problems.Add(path + ": a bus is none of music, ambience, effects, dialogue and interface, so the arrangement's is taken.");
            return null;
        }

        return bus;
    }

    private static MusicCueLeaveType ReadLeave(JsonElement data, string path, List<string> problems)
    {
        string leave = AudioReading.ReadText(data, "leave"u8, "bar");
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

    private static MusicScatterOrderType ReadOrder(JsonElement data, string path, List<string> problems)
    {
        string order = AudioReading.ReadText(data, "order"u8, "random");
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
