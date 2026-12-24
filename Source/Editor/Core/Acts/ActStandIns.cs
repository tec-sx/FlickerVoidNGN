using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Core.Acts;

/// <summary>Finds who may stand in for an act's roles: the people of the open level, then the characters of the content; and for its things the level's.</summary>
public static class ActStandIns
{
    private const string Characters = ".slcharacter";

    private static readonly string[] Shown = new string[] { "tags", "animator", "meshLook", "mover", "prop" };

    public static List<ActStandIn> FindPeople(EditorScene scene)
    {
        List<ActStandIn> found = new List<ActStandIn>();
        IReadOnlyList<SceneEntity> entities = scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            JsonObject entry = entities[i].Entry;
            if (entry.ContainsKey("animator") && entry.ContainsKey("mover"))
            {
                found.Add(Copy(entities[i]));
            }
        }

        ResourceManager resources = scene.Game.Engine.Resources;
        string[] files = resources.List(string.Empty, "*" + Characters);
        for (int i = 0; i < files.Length; i++)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(files[i]);
            JsonObject kinds = MakePerson(resources, files[i]);
            found.Add(new ActStandIn(name, kinds));
        }

        return found;
    }

    /// <summary>The level's things that are drawn, and a plain box.</summary>
    public static List<ActStandIn> FindThings(EditorScene scene)
    {
        List<ActStandIn> found = new List<ActStandIn>();
        IReadOnlyList<SceneEntity> entities = scene.Entities;
        for (int i = 0; i < entities.Count; i++)
        {
            JsonObject entry = entities[i].Entry;
            bool isDrawn = entry.ContainsKey("prop") || entry.ContainsKey("meshLook");
            if (isDrawn && !entry.ContainsKey("animator"))
            {
                found.Add(Copy(entities[i]));
            }
        }

        JsonObject box = new JsonObject();
        box["box"] = new JsonArray(0.3f, 0.3f, 0.3f);
        JsonObject kinds = new JsonObject();
        kinds["solid"] = box;
        found.Add(new ActStandIn("Box", kinds));
        return found;
    }

    /// <summary>Those who carry the tag first; whoever doesn't can still be tried.</summary>
    public static List<ActStandIn> SortPeople(List<ActStandIn> people, string tag)
    {
        List<ActStandIn> sorted = new List<ActStandIn>();
        int carrying = 0;
        for (int i = 0; i < people.Count; i++)
        {
            if (Carries(people[i].Kinds, tag))
            {
                sorted.Insert(carrying, people[i]);
                carrying++;
            }
            else
            {
                sorted.Add(people[i]);
            }
        }

        return sorted;
    }

    /// <summary>Gives the one of the kinds the tag its role takes, if they don't carry it, so what a version asks of them can be tried with anybody.</summary>
    public static void Carry(JsonObject kinds, string tag)
    {
        if (Carries(kinds, tag))
        {
            return;
        }

        JsonArray? tags = kinds["tags"] as JsonArray;
        if (tags is null)
        {
            tags = new JsonArray();
            kinds["tags"] = tags;
        }

        tags.Add(tag);
    }

    /// <summary>The one most like what the act calls it first, a prop before what is only a shape, then the plain box and the others.</summary>
    public static List<ActStandIn> SortThings(List<ActStandIn> things, string name)
    {
        List<ActStandIn> sorted = new List<ActStandIn>(things);
        ActStandIn first = things[things.Count - 1];
        sorted.Remove(first);
        sorted.Insert(0, first);
        int best = 0;
        for (int i = 0; i < things.Count; i++)
        {
            int likeness = Compare(things[i], name);
            if (likeness > best)
            {
                best = likeness;
                first = things[i];
            }
        }

        sorted.Remove(first);
        sorted.Insert(0, first);
        return sorted;
    }

    // What a name ends in is what the thing is: an apple crate is a crate, not an apple.
    private static int Compare(ActStandIn thing, string name)
    {
        if (!thing.Name.Contains(name, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (!thing.Name.EndsWith(name, StringComparison.OrdinalIgnoreCase))
        {
            return 1;
        }

        int likeness = thing.Name == name ? 3 : 2;
        return thing.Kinds.ContainsKey("prop") ? likeness + 2 : likeness;
    }

    // A tag is carried by who has it or one under it.
    private static bool Carries(JsonObject entry, string tag)
    {
        if (tag.Length == 0)
        {
            return true;
        }

        JsonArray? tags = entry["tags"] as JsonArray;
        for (int i = 0; tags is not null && i < tags.Count; i++)
        {
            string carried = tags[i]!.ToString();
            if (carried == tag || carried.StartsWith(tag + ".", StringComparison.Ordinal))
            {
                return true;
            }
        }

        return false;
    }

    private static ActStandIn Copy(SceneEntity entity)
    {
        JsonObject kinds = new JsonObject();
        for (int i = 0; i < Shown.Length; i++)
        {
            JsonNode? kind = entity.Entry[Shown[i]];
            if (kind is not null)
            {
                kinds[Shown[i]] = kind.DeepClone();
            }
        }

        return new ActStandIn(entity.Name, kinds);
    }

    private static JsonObject MakePerson(ResourceManager resources, string path)
    {
        JsonObject animator = new JsonObject();
        animator["actor"] = path;
        JsonObject mover = new JsonObject();
        mover["groundOffset"] = -ReadFloor(resources, path);
        JsonObject kinds = new JsonObject();
        kinds["animator"] = animator;
        kinds["meshLook"] = new JsonObject();
        kinds["mover"] = mover;
        return kinds;
    }

    // How high over a character's place the ground under its feet is, as its file says.
    private static float ReadFloor(ResourceManager resources, string path)
    {
        JsonDocumentOptions options = new JsonDocumentOptions();
        options.CommentHandling = JsonCommentHandling.Skip;
        options.AllowTrailingCommas = true;
        try
        {
            using Stream stream = resources.Open(path);
            using JsonDocument document = JsonDocument.Parse(stream, options);
            JsonElement feet;
            JsonElement floor;
            if (document.RootElement.TryGetProperty("feet", out feet) && feet.TryGetProperty("floor", out floor))
            {
                return floor.GetSingle();
            }
        }
        catch (Exception exception) when (exception is JsonException || exception is IOException || exception is InvalidOperationException)
        {
            return 0;
        }

        return 0;
    }
}
