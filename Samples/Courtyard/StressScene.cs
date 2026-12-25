using System;
using System.Globalization;
using System.IO;
using System.Text.Json.Nodes;
using Straylight.Engine.Services.Resources;

namespace Straylight.Samples.Courtyard;

/// <summary>
/// The courtyard grown into a stress yard: its own entities on a ground four times as wide, ringed by walls, with lantern posts
/// whose lights a few cast shadows, crates and carts, a crowd of keepers walking to the bell, fog volumes, and a night of fog and
/// light shafts. The counts come from the command line, so the cost of each can be read as it grows.
/// </summary>
public static class StressScene
{
    public const string ScenePath = "Scenes/Stress.slscene";
    public const string EnvironmentPath = "Environments/Stress.slenv";

    /// <summary>How far from the bell the yard reaches, in metres.</summary>
    private const float Reach = 44;

    private const int FirstId = 0x1000;

    /// <summary>Adds the stress yard's scene and day to the files, made from the courtyard's in the content folder.</summary>
    public static void Add(string content, StressCounts counts, MemoryFileSource files)
    {
        string courtyard = File.ReadAllText(Path.Combine(content, "Scenes", "Courtyard.slscene"));
        string yard = File.ReadAllText(Path.Combine(content, "Environments", "Yard.slenv"));
        files.Add(ScenePath, MakeScene(courtyard, counts));
        files.Add(EnvironmentPath, MakeEnvironment(yard));
    }

    /// <summary>Writes the stress yard <see cref="Add"/> made into a content folder, such as the sample's own, for the editor to open.</summary>
    public static void Write(MemoryFileSource files, string folder)
    {
        string[] paths = new string[] { ScenePath, EnvironmentPath };
        for (int i = 0; i < paths.Length; i++)
        {
            string path = Path.Combine(folder, paths[i]);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            using Stream from = files.OpenRead(paths[i]);
            using FileStream to = File.Create(path);
            from.CopyTo(to);
            Console.WriteLine("Wrote " + path);
        }
    }

    // The stress yard's scene as a file, from the courtyard's scene text.
    private static string MakeScene(string courtyard, StressCounts counts)
    {
        JsonNode? parsed = JsonNode.Parse(courtyard);
        JsonObject scene = parsed!.AsObject();
        JsonArray entities = scene["entities"]!.AsArray();
        for (int i = 0; i < entities.Count; i++)
        {
            JsonObject entity = entities[i]!.AsObject();
            string name = entity["name"]!.GetValue<string>();
            if (name == "Day")
            {
                JsonObject day = entity["sceneEnvironment"]!.AsObject();
                day["environment"] = EnvironmentPath;
                day["startHour"] = counts.Hour;
            }
        }

        Random random = new Random(counts.Seed);
        int id = FirstId;
        AddGround(entities, ref id);
        AddWalls(entities, ref id);
        AddLanterns(entities, random, counts, ref id);
        AddProps(entities, random, counts, ref id);
        AddCrowd(entities, random, counts, ref id);
        AddFog(entities, random, counts, ref id);
        string written = scene.ToJsonString();
        return written;
    }

    // The stress yard's day: the courtyard's, with fog, haze and light shafts at night.
    private static string MakeEnvironment(string yard)
    {
        JsonNode? parsed = JsonNode.Parse(yard);
        JsonObject environment = parsed!.AsObject();
        JsonObject values = environment["values"]!.AsObject();
        values["fogDensity"] = Flat(0.06f);
        values["beamIntensity"] = Flat(0.6f);
        values["hazeDensity"] = Flat(0.02f);
        string written = environment.ToJsonString();
        return written;
    }

    private static JsonObject Flat(float value)
    {
        JsonObject key = new JsonObject();
        key["time"] = 0;
        key["value"] = value;
        JsonArray keys = new JsonArray();
        keys.Add((JsonNode)key);
        JsonObject curve = new JsonObject();
        curve["keys"] = keys;
        return curve;
    }

    // Eight more grounds round the courtyard's, each 24 m square, so the yard is 72 m across.
    private static void AddGround(JsonArray entities, ref int id)
    {
        for (int x = -1; x <= 1; x++)
        {
            for (int z = -1; z <= 1; z++)
            {
                if (x == 0 && z == 0)
                {
                    continue;
                }

                JsonObject ground = Entity(ref id, "Ground", new Vector(x * 24, -0.5f, z * 24), 0);
                ground["rigidBody"] = Body("static", Box(12, 0.5f, 12));
                ground["meshLook"] = Look("Models/Ground.glb");
                entities.Add((JsonNode)ground);
            }
        }
    }

    // Walls round the edge, a stretch every 4 m.
    private static void AddWalls(JsonArray entities, ref int id)
    {
        float edge = 36;
        for (float along = -34; along <= 34; along += 4)
        {
            JsonNode south = Wall(ref id, new Vector(along, 0, -edge), 0);
            entities.Add(south);
            JsonNode north = Wall(ref id, new Vector(along, 0, edge), 0);
            entities.Add(north);
            JsonNode west = Wall(ref id, new Vector(-edge, 0, along), 90);
            entities.Add(west);
            JsonNode east = Wall(ref id, new Vector(edge, 0, along), 90);
            entities.Add(east);
        }
    }

    private static JsonObject Wall(ref int id, Vector place, float turn)
    {
        JsonObject wall = Entity(ref id, "Wall", new Vector(place.X, 1.5f, place.Z), turn);
        wall["rigidBody"] = Body("static", Box(2, 1.5f, 0.2f));
        wall["meshLook"] = Look("Models/Wall.glb");
        return wall;
    }

    // Lantern posts with a light each, nearest the bell first, the first few casting shadows.
    private static void AddLanterns(JsonArray entities, Random random, StressCounts counts, ref int id)
    {
        for (int i = 0; i < counts.Lights; i++)
        {
            Vector place = Scatter(random, 3, Reach * 0.75f);
            JsonObject post = Entity(ref id, "Lantern Post", new Vector(place.X, 1.3f, place.Z), 0);
            post["rigidBody"] = Body("static", Box(0.1f, 1.3f, 0.1f));
            post["meshLook"] = Look("Models/Post.glb");
            entities.Add((JsonNode)post);

            JsonObject lamp = Entity(ref id, "Lantern", new Vector(place.X, 2.3f, place.Z), 0);
            JsonObject light = new JsonObject();
            float warmth = (float)random.NextDouble();
            light["color"] = Array3(1, 0.6f + (0.2f * warmth), 0.35f + (0.2f * warmth));
            light["intensity"] = 6;
            light["range"] = 7;
            light["sourceRadius"] = 0.1f;
            light["castsShadows"] = i < counts.ShadowedLights;
            lamp["pointLight"] = light;
            entities.Add((JsonNode)lamp);
        }
    }

    // Crates and carts, one in four crates falling at the start and settling.
    private static void AddProps(JsonArray entities, Random random, StressCounts counts, ref int id)
    {
        for (int i = 0; i < counts.Props; i++)
        {
            Vector place = Scatter(random, 4, Reach * 0.75f);
            float turn = (float)(random.NextDouble() * 360);
            JsonObject prop;
            if (i % 5 == 0)
            {
                prop = Entity(ref id, "Cart", new Vector(place.X, 0.6f, place.Z), turn);
                prop["rigidBody"] = Body("static", Box(1.2f, 0.6f, 0.5f));
                prop["meshLook"] = Look("Models/Cart.glb");
            }
            else if (i % 4 == 0)
            {
                prop = Entity(ref id, "Falling Crate", new Vector(place.X, 2 + (float)(random.NextDouble() * 3), place.Z), turn);
                JsonObject body = Body("dynamic", Box(0.4f, 0.4f, 0.4f));
                body["mass"] = 20;
                prop["rigidBody"] = body;
                prop["meshLook"] = Look("Models/Crate.glb");
            }
            else
            {
                prop = Entity(ref id, "Crate", new Vector(place.X, 0.4f, place.Z), turn);
                prop["rigidBody"] = Body("static", Box(0.4f, 0.4f, 0.4f));
                prop["meshLook"] = Look("Models/Crate.glb");
            }

            entities.Add((JsonNode)prop);
        }
    }

    // Keepers walking about the bell, as Cleo does, each its own animator and body.
    private static void AddCrowd(JsonArray entities, Random random, StressCounts counts, ref int id)
    {
        for (int i = 0; i < counts.Crowd; i++)
        {
            Vector place = Scatter(random, 3, Reach * 0.6f);
            JsonObject keeper = Entity(ref id, "Walker", new Vector(place.X, 0.9f, place.Z), 0);
            JsonArray tags = new JsonArray();
            tags.Add((JsonNode)"Role.Keeper");
            keeper["tags"] = tags;
            JsonObject body = Body("kinematic", Capsule(0.3f, 1.8f));
            body["layer"] = "character";
            keeper["rigidBody"] = body;
            JsonObject mover = new JsonObject();
            mover["speed"] = 0.8f + (float)(random.NextDouble() * 0.8);
            mover["groundOffset"] = 0.9f;
            keeper["mover"] = mover;
            JsonObject walker = new JsonObject();
            walker["radius"] = 4 + (float)(random.NextDouble() * 16);
            walker["gather"] = "0000000000000001";
            keeper["walker"] = walker;
            JsonObject animator = new JsonObject();
            animator["actor"] = "Characters/Keeper.slcharacter";
            keeper["animator"] = animator;
            keeper["meshLook"] = new JsonObject();
            entities.Add((JsonNode)keeper);
        }
    }

    // Banks of fog the lanterns and the moon light, 8 by 3 by 8 m.
    private static void AddFog(JsonArray entities, Random random, StressCounts counts, ref int id)
    {
        for (int i = 0; i < counts.FogVolumes; i++)
        {
            Vector place = Scatter(random, 6, Reach * 0.6f);
            JsonObject bank = Entity(ref id, "Fog Bank", new Vector(place.X, 1.5f, place.Z), 0);
            JsonObject volume = new JsonObject();
            volume["shape"] = "box";
            volume["size"] = Array3(8, 3, 8);
            bank["volume"] = volume;
            JsonObject fog = new JsonObject();
            fog["density"] = 0.15f;
            fog["color"] = Array3(0.8f, 0.85f, 0.9f);
            fog["edgeSoftness"] = 0.4f;
            fog["noise"] = 0.5f;
            bank["fog"] = fog;
            entities.Add((JsonNode)bank);
        }
    }

    /// <summary>A place on the ground at least <paramref name="nearest"/> from the bell and at most <paramref name="farthest"/>, in a square.</summary>
    private static Vector Scatter(Random random, float nearest, float farthest)
    {
        while (true)
        {
            float x = (float)((random.NextDouble() * 2) - 1) * farthest;
            float z = (float)((random.NextDouble() * 2) - 1) * farthest;
            if ((x * x) + (z * z) >= nearest * nearest)
            {
                return new Vector(x, 0, z);
            }
        }
    }

    private static JsonObject Entity(ref int id, string name, Vector place, float turn)
    {
        JsonObject entity = new JsonObject();
        entity["id"] = id.ToString("x16", CultureInfo.InvariantCulture);
        id++;
        entity["name"] = name;
        JsonObject transform = new JsonObject();
        transform["position"] = Array3(place.X, place.Y, place.Z);
        if (turn != 0)
        {
            float half = turn * MathF.PI / 360;
            JsonArray rotation = new JsonArray();
            rotation.Add((JsonNode)0f);
            rotation.Add((JsonNode)MathF.Sin(half));
            rotation.Add((JsonNode)0f);
            rotation.Add((JsonNode)MathF.Cos(half));
            transform["rotation"] = rotation;
        }

        entity["transform"] = transform;
        return entity;
    }

    private static JsonObject Body(string kind, JsonObject shape)
    {
        JsonObject body = new JsonObject();
        if (kind != "static")
        {
            body["kind"] = kind;
        }

        body["shape"] = shape;
        return body;
    }

    private static JsonObject Box(float x, float y, float z)
    {
        JsonObject shape = new JsonObject();
        shape["box"] = Array3(x, y, z);
        return shape;
    }

    private static JsonObject Capsule(float radius, float height)
    {
        JsonArray size = new JsonArray();
        size.Add((JsonNode)radius);
        size.Add((JsonNode)height);
        JsonObject shape = new JsonObject();
        shape["capsule"] = size;
        return shape;
    }

    private static JsonObject Look(string mesh)
    {
        JsonObject look = new JsonObject();
        look["mesh"] = mesh;
        return look;
    }

    private static JsonArray Array3(float x, float y, float z)
    {
        JsonArray array = new JsonArray();
        array.Add((JsonNode)x);
        array.Add((JsonNode)y);
        array.Add((JsonNode)z);
        return array;
    }

    /// <summary>A place, kept apart from System.Numerics so the file reads plainly.</summary>
    private readonly struct Vector
    {
        public readonly float X;
        public readonly float Y;
        public readonly float Z;

        public Vector(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }
}
