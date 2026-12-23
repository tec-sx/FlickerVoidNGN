using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Straylight.Engine.Services.Resources;
using Straylight.Extensions.Senses.Subjects;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Senses;

/// <summary>
/// Reads a <c>.slsenses</c> file: <c>{ "settings": { "fullLight": 0.4 }, "noises": [ { "kind": "Noise.Step", "weight": 0.15 } ],
/// "marks": [ { "tag": "Mark.Armed", "range": 12 } ], "wear": [ { "tag": "Worn.Hood", "knownWithin": 3 } ], "grounds":
/// [ { "tag": "Surface.Gravel", "noise": 1.5 } ] }</c>. What is left out stays as it was; what is wrong is told and left out.
/// </summary>
internal static class SensesFile
{
    private static readonly JsonDocumentOptions Options = new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };

    public static void Load(ResourceManager resources, string path, TagRegistry tags, SensesSettings settings, List<string> problems)
    {
        if (!resources.Exists(path))
        {
            problems.Add(path + " can't be found, so the senses have their built-in numbers.");
            return;
        }

        try
        {
            using Stream stream = resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, Options);
            Read(document.RootElement, path, tags, settings, problems);
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException)
        {
            problems.Add(path + " can't be read: " + exception.Message);
        }
    }

    public static void Read(JsonElement root, string path, TagRegistry tags, SensesSettings settings, List<string> problems)
    {
        FieldReader fields = FieldReader.ForFile(root, path, problems);
        FieldReader numbers = fields.Inside("settings"u8);
        ReadSettings(numbers, tags, settings);
        ReadList(fields, "noises"u8, "kind"u8, "weight"u8, 0, 1, path + "'s noise ", tags, settings.Noises, int.MaxValue);
        ReadList(fields, "marks"u8, "tag"u8, "range"u8, 0, 200, path + "'s mark ", tags, settings.Marks, MarkList.MostMarks);
        ReadList(fields, "grounds"u8, "tag"u8, "noise"u8, 0, 4, path + "'s ground ", tags, settings.Grounds, int.MaxValue);
        ReadWear(fields, path, tags, settings);
        fields.TellUnread();
    }

    private static void ReadSettings(FieldReader fields, TagRegistry tags, SensesSettings settings)
    {
        settings.RoomKind = ReadTag(fields, "roomKind"u8, tags, settings.RoomKind);
        settings.DarkLight = fields.Number("darkLight"u8, settings.DarkLight, 0, 10);
        settings.FullLight = fields.Number("fullLight"u8, settings.FullLight, 0.001f, 10);
        if (settings.FullLight <= settings.DarkLight)
        {
            fields.Tell("fullLight"u8, "is not above darkLight, so both are as built in.");
            settings.DarkLight = 0.03f;
            settings.FullLight = 0.4f;
        }

        settings.StillSight = fields.Number("stillSight"u8, settings.StillSight, 0, 4);
        settings.RunSight = fields.Number("runSight"u8, settings.RunSight, 0, 4);
        settings.WalkSpeed = fields.Number("walkSpeed"u8, settings.WalkSpeed, 0.1f, 20);
        settings.RunSpeed = fields.Number("runSpeed"u8, settings.RunSpeed, 0.1f, 40);
        if (settings.RunSpeed <= settings.WalkSpeed)
        {
            fields.Tell("runSpeed"u8, "is not above walkSpeed, so it is twice that.");
            settings.RunSpeed = settings.WalkSpeed * 2;
        }

        settings.CrowdKind = ReadTag(fields, "crowdKind"u8, tags, settings.CrowdKind);
        settings.CrowdRadius = fields.Number("crowdRadius"u8, settings.CrowdRadius, 0, 20);
        settings.CrowdWeight = fields.Number("crowdWeight"u8, settings.CrowdWeight, 0, 10);
        settings.FogSight = fields.Number("fogSight"u8, settings.FogSight, 0, 10);
        settings.RainSight = fields.Number("rainSight"u8, settings.RainSight, 0, 1);
        settings.Faint = fields.Number("faint"u8, settings.Faint, 0.001f, 1);
        settings.Clear = fields.Number("clear"u8, settings.Clear, 0.001f, 1);
        if (settings.Clear <= settings.Faint)
        {
            fields.Tell("clear"u8, "is not above faint, so both are as built in.");
            settings.Faint = 0.1f;
            settings.Clear = 0.35f;
        }

        settings.NearStrength = fields.Number("nearStrength"u8, settings.NearStrength, 0, 1);
        settings.SampleInterval = fields.Number("sampleInterval"u8, settings.SampleInterval, 0.02f, 10);
        settings.SamplesPerFrame = (int)fields.Number("samplesPerFrame"u8, settings.SamplesPerFrame, 1, 100000);
        settings.Occluded = fields.Number("occluded"u8, settings.Occluded, 1, 100);
        settings.ThroughWalls = fields.Number("throughWalls"u8, settings.ThroughWalls, 1, 100);
        settings.RainMask = fields.Number("rainMask"u8, settings.RainMask, 0, 1);
        settings.IndoorRain = fields.Number("indoorRain"u8, settings.IndoorRain, 0, 1);
        settings.ImpactSpeed = fields.Number("impactSpeed"u8, settings.ImpactSpeed, 0.1f, 100);
        settings.ImpactLoudness = fields.Number("impactLoudness"u8, settings.ImpactLoudness, 0, 4);
        settings.SmellSeconds = fields.Number("smellSeconds"u8, settings.SmellSeconds, 0.05f, 600);
        settings.TellInterval = fields.Number("tellInterval"u8, settings.TellInterval, 0.05f, 60);
        settings.TellSeconds = fields.Number("tellSeconds"u8, settings.TellSeconds, 0, 60);
        settings.MostHops = fields.Int("mostHops"u8, settings.MostHops, 0, 100);
    }

    private static Tag ReadTag(FieldReader fields, ReadOnlySpan<byte> name, TagRegistry tags, Tag fallback)
    {
        Tag tag = fields.KnownTag(name, tags);
        if (tag.IsNone)
        {
            return fallback;
        }

        return tag;
    }

    // A tag of the list there already, as the built-in noises are, takes the file's number.
    private static void ReadList(FieldReader fields, ReadOnlySpan<byte> list, ReadOnlySpan<byte> key, ReadOnlySpan<byte> number, float least, float most, string where, TagRegistry tags, List<TagNumber> into, int mostRows)
    {
        JsonElement rows;
        if (!fields.TryGetList(list, out rows))
        {
            return;
        }

        HashSet<Tag> named = new HashSet<Tag>();
        int index = 0;
        foreach (JsonElement row in rows.EnumerateArray())
        {
            FieldReader item = fields.Over(row, where + index);
            index++;
            Tag tag;
            if (!TryReadNew(item, key, tags, named, out tag))
            {
                continue;
            }

            if (into.Count == mostRows)
            {
                item.TellWhole("is one more than the " + mostRows + " there may be, so it is left out.");
                continue;
            }

            float value = item.Number(number, 1, least, most);
            Put(into, new TagNumber(tag, value));
        }
    }

    private static void Put(List<TagNumber> into, TagNumber row)
    {
        for (int i = 0; i < into.Count; i++)
        {
            if (into[i].Tag == row.Tag)
            {
                into[i] = row;
                return;
            }
        }

        into.Add(row);
    }

    private static void ReadWear(FieldReader fields, string path, TagRegistry tags, SensesSettings settings)
    {
        JsonElement rows;
        if (!fields.TryGetList("wear"u8, out rows))
        {
            return;
        }

        HashSet<Tag> named = new HashSet<Tag>();
        int index = 0;
        foreach (JsonElement row in rows.EnumerateArray())
        {
            FieldReader item = fields.Over(row, path + "'s wear " + index);
            index++;
            Tag tag;
            if (!TryReadNew(item, "tag"u8, tags, named, out tag))
            {
                continue;
            }

            WearFactor factor = new WearFactor();
            factor.Tag = tag;
            factor.Sight = item.Number("sight"u8, 1, 0, 4);
            factor.Noise = item.Number("noise"u8, 1, 0, 4);
            factor.KnownWithin = item.Number("knownWithin"u8, float.MaxValue, 0, float.MaxValue);
            settings.Wear.Add(factor);
        }
    }

    private static bool TryReadNew(FieldReader item, ReadOnlySpan<byte> key, TagRegistry tags, HashSet<Tag> named, out Tag tag)
    {
        tag = item.KnownTag(key, tags);
        if (tag.IsNone)
        {
            item.TellWhole("names no known tag, so it is left out.");
            return false;
        }

        if (!named.Add(tag))
        {
            item.TellWhole("is listed twice, so the first stays.");
            return false;
        }

        return true;
    }
}
