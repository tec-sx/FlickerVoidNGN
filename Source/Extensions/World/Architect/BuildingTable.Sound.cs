using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics.Shapes;
using Straylight.Framework.Physics.Triggers;
using Straylight.Framework.Rules;

namespace Straylight.Extensions.Architect;

/// <content>What the ear knows of a building: its rooms as areas that ring, and the ways sound takes between them.</content>
public sealed partial class BuildingTable
{
    private const ulong PortalPart = 26;
    private const ulong FloorPortalPart = 27;

    private const float DoorLoss = 8;
    private const float GlassLoss = 6;

    // A room of the first width rings least, one of the second most.
    private const float SmallRoom = 2;
    private const float LargeRoom = 20;
    private const float LeastRing = 0.1f;
    private const float Damping = 0.5f;

    private readonly List<BuildingPortal> _portals = new List<BuildingPortal>();
    private readonly Tag _roomKind;

    /// <summary>The ways sound takes through the buildings of the loaded scenes, in no order.</summary>
    public IReadOnlyList<BuildingPortal> Portals
    {
        get
        {
            return _portals;
        }
    }

    /// <summary>Grows whenever a building was made, changed or went, so whoever copies the portals knows when to look again.</summary>
    public long PortalChanges { get; private set; }

    // The room's area under the kind Audio and Senses ask for, as large as its indoor volume, and how it rings.
    private void PlaceSoundRoom(Entity part, PlanRoom room, Vector3 size)
    {
        TriggerTable triggers = _game.Physics.Triggers;
        ShapeTable shapes = _game.Physics.Shapes;
        Vector3 half = size / 2;
        if (triggers.Has(part) && shapes.GetSize(triggers.GetShape(part)) != half)
        {
            triggers.Remove(part);
        }

        if (!triggers.Has(part))
        {
            ShapeHandle box = shapes.AddBox(half);
            triggers.Add(part, box, _roomKind, Tag.None);
            shapes.Release(box);
        }

        AudioManager? audio = _game.Audio;
        if (audio is null)
        {
            return;
        }

        if (room.Reverb <= 0)
        {
            audio.Rooms.Remove(part);
            return;
        }

        float width = MathF.Cbrt(size.X * size.Y * size.Z);
        float share = Math.Clamp((width - SmallRoom) / (LargeRoom - SmallRoom), 0, 1);
        float ring = LeastRing + ((1 - LeastRing) * share);
        AudioRoom rings = new AudioRoom(room.Reverb, ring, Damping, audio.Mix.Indoors);
        audio.Rooms.Set(part, in rings);
    }

    // An opening's way for sound, in its middle, shut by its door or its glass.
    private void PlacePortal(Entity building, Building record, int storey, int opening, PlanOpening look, in OpeningShape shape, in Transform place, Entity leaf)
    {
        float height = shape.Top - shape.Bottom;
        Transform middle = place;
        middle.Position.Y += height / 2;
        float loss = 0;
        if (look.Door is not null)
        {
            loss = DoorLoss;
        }
        else if (look.Window && look.Glass)
        {
            loss = GlassLoss;
        }

        EntityId id = PartId(PortalPart, (ulong)storey, (ulong)opening);
        string what = opening.ToString(CultureInfo.InvariantCulture);
        AddPortal(building, record, id, storey, what, in middle, new Vector2(shape.Width, height), loss, leaf);
    }

    // The holes in a storey's floor, a stair's too: ways that are never shut, in the slab's middle and facing up.
    private void PlaceFloorPortals(Entity building, Building record, PlanStorey storey, List<Vector2> holes)
    {
        for (int i = 0; i < holes.Count / 2; i++)
        {
            Vector2 min = holes[i * 2];
            Vector2 max = holes[(i * 2) + 1];
            Vector2 middle = (min + max) / 2;
            Transform place = Transform.Identity;
            place.Position = new Vector3(middle.X, storey.Level - (record.Plan.Floor / 2), middle.Y);
            place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitX, -MathF.PI / 2);
            EntityId id = PartId(FloorPortalPart, (ulong)storey.Id, (ulong)i);
            string what = "floor" + SlabNumber(i);
            AddPortal(building, record, id, storey.Id, what, in place, max - min, 0, Entity.None);
        }
    }

    private void AddPortal(Entity building, Building record, EntityId id, int storey, string what, in Transform place, Vector2 size, float loss, Entity leaf)
    {
        MadePart? part = FindPart(record, id);
        if (part is null)
        {
            string name = PartName("portal", storey, what);
            part = MakePart(building, record, building, id, name, in place);
        }
        else
        {
            part.Kept = true;
            _game.Transforms.SetLocal(part.Entity, in place);
        }

        BuildingPortal portal = new BuildingPortal();
        portal.Portal = part.Entity;
        portal.Building = building;
        portal.Size = size;
        portal.ClosedLoss = loss;
        portal.Leaf = leaf;
        MadePortal made = new MadePortal();
        made.Piece = _making;
        made.Portal = portal;
        record.Portals.Add(made);
    }

    private void RemovePortals(Entity building)
    {
        PortalChanges++;
        for (int i = _portals.Count - 1; i >= 0; i--)
        {
            if (_portals[i].Building == building)
            {
                _portals.RemoveAt(i);
            }
        }
    }

    /// <summary>A way for sound and the storey it was made with.</summary>
    private struct MadePortal
    {
        public MadePiece? Piece;
        public BuildingPortal Portal;
    }
}
