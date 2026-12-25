using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json.Nodes;

using Straylight.Extensions.Acts.Files;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Acts;

/// <summary>What stands on the stage: its ground and lamp, whoever stands in where they come from, their ghosts, and the pieces of a level put there.</summary>
public sealed partial class ActStage
{
    /// <summary>How far behind their mark, and to its right, somebody comes from until they are dragged elsewhere.</summary>
    private const float Behind = 0.9f;
    private const float Aside = 0.35f;

    private readonly Dictionary<string, Vector3> _starts = new Dictionary<string, Vector3>(StringComparer.Ordinal);

    protected override void WriteEntities(JsonArray entities)
    {
        JsonObject ground = MakeSolid(new Vector3(GroundSize, 1, GroundSize));
        Add(entities, GroundId, "Ground", new Vector3(0, -1, 0), 1, ground);
        JsonObject lamp = new JsonObject();
        lamp["range"] = 16;
        lamp["intensity"] = 24;
        lamp["castsShadows"] = true;
        JsonObject light = new JsonObject();
        light["pointLight"] = lamp;
        Add(entities, LampId, "Lamp", new Vector3(2.6f, 4.2f, 2.8f), 1, light);
        ActFile? file = _editing.File;
        ulong next = FirstPieceId;
        for (int i = 0; i < _pieces.Count; i++)
        {
            ActPiece piece = _pieces[i];
            for (int j = 0; j < piece.Boxes.Length; j += 2)
            {
                EntityId id = new EntityId(next);
                next++;
                if (piece.IsThere)
                {
                    JsonObject box = MakeSolid(piece.Boxes[j + 1]);
                    // Whatever a version asks to be beside, a piece is.
                    box["tags"] = FindTags(file);
                    Add(entities, id, piece.Name, piece.Place + piece.Boxes[j], 1, box);
                }
            }
        }

        bool hasGhost = false;
        for (int role = 0; file is not null && role < file.People; role++)
        {
            hasGhost |= _editing.GetGhost(role) > 0;
        }

        for (int role = 0; file is not null && role < file.Roles.Length; role++)
        {
            ActStandIn? standIn = _editing.GetStandIn(role);
            if (standIn is null)
            {
                continue;
            }

            Vector3 start = file.Roles[role].IsThing ? Vector3.Zero : GetStart(file, role);
            float yaw = GetWrittenFacing(file, role);
            float size = _editing.GetSize(role);
            JsonObject kinds = (JsonObject)standIn.Kinds.DeepClone();
            if (!file.Roles[role].Accepts.IsNone)
            {
                string accepted = Scene.Game.Tags.GetName(file.Roles[role].Accepts);
                ActStandIns.Carry(kinds, accepted);
            }

            AddWho(entities, IdOf(role), file.Roles[role].Name, start, yaw, size, kinds);
            if (hasGhost)
            {
                float ghost = _editing.GetGhost(role);
                JsonObject seenThrough = MakeGhost(standIn.Kinds);
                AddWho(entities, GhostIdOf(role), file.Roles[role].Name + " as a ghost", start, yaw, ghost > 0 ? ghost : size, seenThrough);
            }
        }
    }

    private static EntityId IdOf(int role)
    {
        return new EntityId(FirstId + (ulong)role);
    }

    private static EntityId GhostIdOf(int role)
    {
        return new EntityId(FirstGhostId + (ulong)role);
    }

    private static JsonObject MakeSolid(Vector3 size)
    {
        JsonObject box = new JsonObject();
        box["box"] = new JsonArray(size.X, size.Y, size.Z);
        box["material"] = GroundMaterial;
        JsonObject kinds = new JsonObject();
        kinds["solid"] = box;
        return kinds;
    }

    // Only what is posed and stands: a ghost is drawn as lines and is nothing to anybody.
    private static JsonObject MakeGhost(JsonObject kinds)
    {
        JsonObject ghost = new JsonObject();
        JsonNode? animator = kinds["animator"];
        JsonNode? mover = kinds["mover"];
        if (animator is not null && mover is not null)
        {
            ghost["animator"] = animator.DeepClone();
            ghost["mover"] = mover.DeepClone();
        }

        return ghost;
    }

    private static void AddWho(JsonArray entities, EntityId id, string name, Vector3 start, float yaw, float size, JsonObject kinds)
    {
        JsonObject? mover = kinds["mover"] as JsonObject;
        Vector3 place = start;
        if (mover is not null)
        {
            float lift = ReadNumber(mover["groundOffset"]) * size;
            mover["groundOffset"] = lift;
            place.Y += lift;
        }

        JsonObject added = Add(entities, id, name, place, size, kinds);
        Quaternion turned = Quaternion.CreateFromAxisAngle(Vector3.UnitY, yaw);
        added["rotation"] = new JsonArray(turned.X, turned.Y, turned.Z, turned.W);
    }

    private static float ReadNumber(JsonNode? number)
    {
        return number is null ? 0 : (float)number;
    }

    private static JsonObject Add(JsonArray entities, EntityId id, string name, Vector3 position, float size, JsonObject kinds)
    {
        JsonObject place = new JsonObject();
        place["position"] = new JsonArray(position.X, position.Y, position.Z);
        if (size != 1)
        {
            place["scale"] = new JsonArray(size, size, size);
        }

        kinds["id"] = id.ToString();
        kinds["name"] = name;
        kinds["transform"] = place;
        entities.Add(kinds);
        return place;
    }

    // The names of what the versions need something beside them to be.
    private JsonArray FindTags(ActFile? file)
    {
        JsonArray names = new JsonArray();
        for (int i = 0; file is not null && i < file.Versions.Length; i++)
        {
            ActNeed[] needs = file.Versions[i].Needs;
            for (int j = 0; j < needs.Length; j++)
            {
                if (needs[j].Type == ActNeedType.Beside)
                {
                    names.Add(Scene.Game.Tags.GetName(needs[j].Tag));
                }
            }
        }

        return names;
    }

    // Where they were dragged to, else a little way behind their mark; one who stays, or whom the spot is at, is on it already.
    private Vector3 GetStart(ActFile file, int role)
    {
        Vector3 start;
        if (_starts.TryGetValue(file.Roles[role].Name, out start))
        {
            return start;
        }

        Vector3 mark = GetWrittenMark(file, role);
        if (_editing.Shown < 0 || !Walks(file, role))
        {
            return mark;
        }

        float yaw = GetWrittenFacing(file, role);
        Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        Vector3 right = new Vector3(-ahead.Z, 0, ahead.X);
        return mark - (Behind * ahead) + (Aside * right);
    }

    private bool Walks(ActFile file, int role)
    {
        return role != file.Spot.At && !file.Versions[_editing.Shown].Marks[role].Stays;
    }

    private void MoveStart(int role, Vector3 at)
    {
        Vector2 place = ToSnap(new Vector2(at.X, at.Z));
        _starts[_editing.File!.Roles[role].Name] = new Vector3(place.X, 0, place.Y);
    }

    private static Vector2 ToSnap(Vector2 at)
    {
        return new Vector2(MathF.Round(at.X / Snap) * Snap, MathF.Round(at.Y / Snap) * Snap);
    }

    // The mark as the file has it, before a fit moves it.
    private Vector3 GetWrittenMark(ActFile file, int role)
    {
        if (_editing.Shown < 0)
        {
            return Vector3.Zero;
        }

        ActVersion version = file.Versions[_editing.Shown];
        if (!IsOnRing(version, role))
        {
            Vector2 at = version.Marks[role].At;
            return new Vector3(-at.X, 0, at.Y);
        }

        float angle = GetRingAngle(version, role);
        return version.RingRadius * new Vector3(-MathF.Sin(angle), 0, MathF.Cos(angle));
    }

    private float GetWrittenFacing(ActFile file, int role)
    {
        if (_editing.Shown < 0)
        {
            return 0;
        }

        ActVersion version = file.Versions[_editing.Shown];
        if (!IsOnRing(version, role))
        {
            return version.Marks[role].Facing;
        }

        return MathF.PI - GetRingAngle(version, role);
    }

    // Everybody of the ring is there on a stage.
    private static float GetRingAngle(ActVersion version, int role)
    {
        int at = Array.IndexOf(version.Ring, role);
        return MathF.PI + (MathF.Tau * at / version.Ring.Length);
    }

    private static bool IsOnRing(ActVersion version, int role)
    {
        return Array.IndexOf(version.Ring, role) >= 0;
    }

    // Shows the scene anew and has everybody asked again about what stands there now.
    private void StandAnew()
    {
        _revision = -1;
        Show();
    }
}
