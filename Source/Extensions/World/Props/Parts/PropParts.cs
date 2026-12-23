using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Props.Files;
using Straylight.Extensions.Props.Holding;
using Straylight.Extensions.Props.Making;
using Straylight.Framework;
using Straylight.Framework.Entities;
using Straylight.Framework.Physics;
using Straylight.Framework.Physics.Joints;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Props.Parts;

/// <summary>
/// The parts of props that move: doors, drawers and lids a motor opens and shuts, and wheels and signs that swing by themselves. A part
/// is its number in the file. What stands in the way of a motor for a moment sends the part back.
/// </summary>
public sealed class PropParts
{
    // A part that has not come this share of its way nearer in so many seconds is kept from it.
    private const float LeastMove = 0.01f;
    private const float MostStuck = 0.4f;

    // What a free part resists with where its file does not say: this share of its own weight at its own length.
    private const float FreeFriction = 0.02f;
    private const float Gravity = 9.81f;

    private readonly Game _game;
    private readonly PropTable _props;
    private readonly List<Entity> _moving = new List<Entity>();

    internal PropParts(Game game, PropTable props)
    {
        _game = game;
        _props = props;
    }

    /// <summary>The number of the part in the prop's file; -1 for none that moves.</summary>
    public int Find(Entity prop, string name)
    {
        PropFile file = _props.GetFile(prop);
        int part = file.FindPart(name);
        if (part >= 0 && file.Parts[part].Joint.Type == PropJointType.None)
        {
            part = file.FindMoving(part);
        }

        return part;
    }

    /// <summary>The first part a motor moves; -1 for none.</summary>
    public int FindFirst(Entity prop)
    {
        PropFile file = _props.GetFile(prop);
        for (int i = 0; i < file.Parts.Length; i++)
        {
            if (file.Parts[i].Joint.Type != PropJointType.None && file.Parts[i].Joint.Drive == PropDriveType.Toggle)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>The part an entity of a prop is; -1 for one that is no moving part.</summary>
    public int FindPart(Entity entity)
    {
        Entity prop = _props.FindProp(entity);
        if (prop.IsNone || prop == entity)
        {
            return -1;
        }

        ref PropRow row = ref _props.Get(prop);
        int slot = -1;
        if (row.Rig is not null)
        {
            slot = Array.IndexOf(row.Rig.Parts, entity);
        }

        if (slot < 0)
        {
            return -1;
        }

        return row.Model.Groups[slot + 1].Part;
    }

    /// <summary>The part's entity; none for one that does not move or lies in pieces.</summary>
    public Entity GetEntity(Entity prop, int part)
    {
        ref PropRow row = ref _props.Get(prop);
        int slot = GetSlot(in row, part);
        if (slot < 0)
        {
            return Entity.None;
        }

        return row.Rig!.Parts[slot];
    }

    /// <summary>How far it stands open now: 0 shut to 1.</summary>
    public float GetShare(Entity prop, int part)
    {
        ref PropRow row = ref _props.Get(prop);
        int slot = GetSlot(in row, part);
        if (slot < 0)
        {
            return 0;
        }

        float open = row.Model.File.Parts[part].Joint.Open;
        return _game.Physics.Joints.GetValue(row.Rig!.Joints[slot]) / open;
    }

    /// <summary>Whether it is open or on its way to be.</summary>
    public bool IsOpen(Entity prop, int part)
    {
        ref PropRow row = ref _props.Get(prop);
        int slot = GetSlot(in row, part);
        return slot >= 0 && row.Rig!.Shares[slot] > 0;
    }

    /// <summary>Has its motor open or shut it, and those that follow it; false for a part no motor moves.</summary>
    public bool Open(Entity prop, int part, bool open, Entity by)
    {
        ref PropRow row = ref _props.Get(prop);
        int slot = GetSlot(in row, part);
        if (slot < 0 || row.Model.File.Parts[part].Joint.Drive != PropDriveType.Toggle)
        {
            return false;
        }

        float share = 0;
        if (open)
        {
            share = 1;
        }

        Drive(ref row, slot, share);
        for (int i = 0; i < row.Rig!.Parts.Length; i++)
        {
            ref readonly PropJoint joint = ref row.Model.File.Parts[row.Model.Groups[i + 1].Part].Joint;
            if (joint.Drive == PropDriveType.Follows && joint.Leader == part)
            {
                Drive(ref row, i, share);
            }
        }

        row.IsUsed = true;
        row.Hand = by;
        row.HandUntil = _props.Contacts.Now + HoldTable.HandSeconds;
        return true;
    }

    /// <summary>Stands the part so far open at once, with no motion and nothing told.</summary>
    public void SetShare(Entity prop, int part, float share)
    {
        ref PropRow row = ref _props.Get(prop);
        int slot = GetSlot(in row, part);
        if (slot >= 0)
        {
            Put(in row, row.Rig!, slot, share);
        }
    }

    internal void Make(in PropRow row, PropRig rig, PropRig? before)
    {
        ModelGroup[] groups = row.Model.Groups;
        int count = groups.Length - 1;
        rig.Parts = new Entity[count];
        rig.Joints = new JointHandle[count];
        rig.Shares = new float[count];
        rig.Left = new float[count];
        rig.Stuck = new float[count];
        rig.Moving = new bool[count];
        rig.Turned = new bool[count];
        bool isLoose = row.Has(PropFlags.Loose);
        for (int i = 0; i < count; i++)
        {
            ModelGroup group = groups[i + 1];
            ref readonly PropPart part = ref row.Model.File.Parts[group.Part];
            int under = row.Model.FindGroup(part.Parent);
            Entity holder = row.Entity;
            Vector3 origin = Vector3.Zero;
            if (under > 0)
            {
                holder = rig.Parts[under - 1];
                origin = groups[under].Origin;
            }

            // One on a prop that moves is moved by its own body alone, so it hangs under nothing.
            Transform place = Transform.Identity;
            place.Position = group.Origin - origin;
            Entity parent = holder;
            if (isLoose)
            {
                Matrix4x4 world = _game.Transforms.GetWorld(holder);
                place.Position = Vector3.Transform(place.Position, world);
                place.Rotation = _game.Transforms.GetWorldRotation(holder);
                parent = Entity.None;
            }

            Entity entity = _props.MakeOwn(in row, (ulong)part.Id, part.Name, in place, parent);
            rig.Parts[i] = entity;
            _props.Draw(in row, group, entity);
            _props.AddBody(group, entity, true, PhysicsLayerType.Loose, false);
            rig.Joints[i] = Hang(entity, holder, group, in part.Joint);
            if (before is not null && before.Shares.Length == count && before.Shares[i] > 0)
            {
                Put(in row, rig, i, before.Shares[i]);
            }
        }
    }

    internal void Forget(Entity prop)
    {
        _moving.Remove(prop);
    }

    /// <summary>Tells the parts that arrived, and turns back those that are kept from it.</summary>
    internal void Update(float seconds)
    {
        for (int i = _moving.Count - 1; i >= 0; i--)
        {
            ref PropRow row = ref _props.Get(_moving[i]);
            bool isMoving = false;
            for (int slot = 0; slot < row.Rig!.Moving.Length; slot++)
            {
                if (row.Rig.Moving[slot])
                {
                    isMoving |= Follow(in row, slot, seconds);
                }
            }

            if (!isMoving)
            {
                _moving.RemoveAt(i);
            }
        }
    }

    private bool Follow(in PropRow row, int slot, float seconds)
    {
        PropRig rig = row.Rig!;
        JointTable joints = _game.Physics.Joints;
        int part = row.Model.Groups[slot + 1].Part;
        ref readonly PropJoint joint = ref row.Model.File.Parts[part].Joint;
        if (joints.IsAtTarget(rig.Joints[slot]))
        {
            rig.Moving[slot] = false;
            PropEventType type = PropEventType.Closed;
            if (rig.Shares[slot] > 0)
            {
                type = PropEventType.Opened;
            }

            _props.Tell(type, row.Entity, row.Hand, part, 0);
            return false;
        }

        float value = joints.GetValue(rig.Joints[slot]) / joint.Open;
        float left = MathF.Abs(rig.Shares[slot] - value);
        if (left < rig.Left[slot] - LeastMove)
        {
            rig.Left[slot] = left;
            rig.Stuck[slot] = 0;
            return true;
        }

        rig.Stuck[slot] += seconds;
        if (rig.Stuck[slot] < MostStuck)
        {
            return true;
        }

        // Kept from where it came from too, it stays where it is.
        rig.Stuck[slot] = 0;
        rig.Left[slot] = float.MaxValue;
        if (rig.Turned[slot])
        {
            rig.Shares[slot] = Math.Clamp(value, 0, 1);
        }
        else
        {
            rig.Shares[slot] = 1 - MathF.Round(rig.Shares[slot]);
        }

        rig.Turned[slot] = true;
        joints.SetTarget(rig.Joints[slot], rig.Shares[slot] * joint.Open, joint.Speed);
        return true;
    }

    private void Drive(ref PropRow row, int slot, float share)
    {
        PropRig rig = row.Rig!;
        ref readonly PropJoint joint = ref row.Model.File.Parts[row.Model.Groups[slot + 1].Part].Joint;
        rig.Shares[slot] = share;
        rig.Turned[slot] = false;
        rig.Stuck[slot] = 0;
        rig.Left[slot] = float.MaxValue;
        rig.Moving[slot] = true;
        _game.Physics.Joints.SetTarget(rig.Joints[slot], share * joint.Open, joint.Speed);
        if (!_moving.Contains(row.Entity))
        {
            _moving.Add(row.Entity);
        }
    }

    private void Put(in PropRow row, PropRig rig, int slot, float share)
    {
        ModelGroup group = row.Model.Groups[slot + 1];
        ref readonly PropPart part = ref row.Model.File.Parts[group.Part];
        int under = row.Model.FindGroup(part.Parent);
        Entity holder = row.Entity;
        Vector3 at = group.Origin;
        if (under > 0)
        {
            holder = rig.Parts[under - 1];
            at -= row.Model.Groups[under].Origin;
        }

        float value = share * part.Joint.Open;
        Quaternion turn = Quaternion.Identity;
        if (part.Joint.Type == PropJointType.Hinge)
        {
            turn = Quaternion.CreateFromAxisAngle(part.Joint.Axis, value);
        }
        else
        {
            at += part.Joint.Axis * value;
        }

        Matrix4x4 world = _game.Transforms.GetWorld(holder);
        Vector3 position = Vector3.Transform(at, world);
        Quaternion rotation = _game.Transforms.GetWorldRotation(holder) * turn;
        PhysicsManager physics = _game.Physics;
        rig.Shares[slot] = share;
        rig.Moving[slot] = false;
        physics.SetPlace(rig.Parts[slot], position, rotation);
        if (part.Joint.Drive != PropDriveType.Free)
        {
            physics.Joints.SetTarget(rig.Joints[slot], value, 0);
        }
    }

    private JointHandle Hang(Entity entity, Entity holder, ModelGroup group, in PropJoint joint)
    {
        Vector3 reach = group.Bounds.Extents;
        float arm = MathF.Max(reach.X, MathF.Max(reach.Y, reach.Z));
        bool isFree = joint.Drive == PropDriveType.Free;
        float friction = joint.Friction;
        if (joint.Type == PropJointType.Hinge)
        {
            if (friction < 0)
            {
                friction = FreeFriction * group.Mass * Gravity * arm;
            }

            HingeDescription hinge = new HingeDescription();
            hinge.Axis = joint.Axis;
            hinge.Min = joint.Min;
            hinge.Max = joint.Max;
            hinge.IsFree = isFree;
            hinge.Friction = friction;
            hinge.Frequency = joint.Spring;
            return _game.Physics.Joints.AddHinge(entity, holder, in hinge);
        }

        if (friction < 0)
        {
            friction = FreeFriction * group.Mass * Gravity;
        }

        SliderDescription slider = new SliderDescription();
        slider.Axis = joint.Axis;
        slider.Min = joint.Min;
        slider.Max = joint.Max;
        slider.IsFree = isFree;
        slider.Friction = friction;
        return _game.Physics.Joints.AddSlider(entity, holder, in slider);
    }

    private static int GetSlot(in PropRow row, int part)
    {
        if (row.Rig is null)
        {
            return -1;
        }

        for (int i = 0; i < row.Rig.Parts.Length; i++)
        {
            if (row.Model.Groups[i + 1].Part == part)
            {
                return i;
            }
        }

        return -1;
    }
}
