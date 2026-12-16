using System.Collections.Generic;
using System.Text.Json.Nodes;

using Straylight.Framework.Gameplay.Animation.Actors;

namespace Straylight.Editor.Assets.Characters;

/// <summary>A character's levels of detail as the file writes them, and plain copies of them, which an edit changes before they are written.</summary>
public static class ActorLodJson
{
    public static JsonArray Write(List<ActorLod> lods)
    {
        JsonArray written = new JsonArray();
        foreach (ActorLod lod in lods)
        {
            JsonObject level = new JsonObject();
            level["switchBelow"] = lod.SwitchBelow;
            level["drop"] = WriteNames(lod.Drop);
            level["keep"] = WriteNames(lod.Keep);
            level["maxWeights"] = lod.MaxWeights;
            JsonObject meshes = new JsonObject();
            foreach (KeyValuePair<string, ActorLodMesh> mesh in lod.Meshes)
            {
                JsonObject entry = new JsonObject();
                if (mesh.Value.File.Length > 0)
                {
                    entry["file"] = mesh.Value.File;
                }

                entry["keep"] = mesh.Value.Keep;
                meshes[mesh.Key] = entry;
            }

            level["meshes"] = meshes;
            level["off"] = WriteNames(lod.Off);
            written.Add(level);
        }

        return written;
    }

    public static List<ActorLod> Copy(List<ActorLod> lods)
    {
        List<ActorLod> copies = new List<ActorLod>();
        foreach (ActorLod lod in lods)
        {
            ActorLod copy = new ActorLod();
            copy.SwitchBelow = lod.SwitchBelow;
            copy.Drop = new List<string>(lod.Drop);
            copy.Keep = new List<string>(lod.Keep);
            copy.MaxWeights = lod.MaxWeights;
            copy.Off = new List<string>(lod.Off);
            foreach (KeyValuePair<string, ActorLodMesh> mesh in lod.Meshes)
            {
                ActorLodMesh entry = new ActorLodMesh();
                entry.File = mesh.Value.File;
                entry.Keep = mesh.Value.Keep;
                copy.Meshes[mesh.Key] = entry;
            }

            copies.Add(copy);
        }

        return copies;
    }

    private static JsonArray WriteNames(List<string> names)
    {
        JsonArray written = new JsonArray();
        foreach (string name in names)
        {
            written.Add(name);
        }

        return written;
    }
}
