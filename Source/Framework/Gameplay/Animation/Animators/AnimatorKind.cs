using System;
using System.Collections.Generic;
using System.Numerics;
using System.Text.Json;
using Straylight.Framework.Entities;
using Straylight.Framework.Gameplay.Animation.Actors;
using Straylight.Framework.Gameplay.Animation.Graphs;
using Straylight.Framework.Gameplay.Animation.Skeletons;
using Straylight.Framework.Gameplay.Animation.Logic;
using Straylight.Framework.Gameplay.Animation.Timelines;
using Straylight.Framework.Saves;
using Straylight.Framework.Scenes;

namespace Straylight.Framework.Gameplay.Animation.Animators;

/// <summary>
/// Animators in scene files: <c>"animator": { "actor": "Characters/Keeper.slactor", "plays": { "FullBody": "Animations/Idle.slclip" },
/// "parameters": { "Sitting": 1 } }</c>, or a <c>setup</c>, <c>skeleton</c> and <c>model</c> of its own, with <c>motions</c> pushed
/// over the actor's, the <c>fade</c> between plays, its <c>speed</c> and whether it measures its motion (<c>measureMotion</c>);
/// all may be left out but an actor or a model. Saves keep what each actor plays and where in it, its machines, the values
/// and places the game gave it and the timeline it plays; a save laid back plays on from there.
/// </summary>
internal sealed class AnimatorKind : ComponentKind
{
    public const string Key = "animator";

    private readonly AnimatorTable _animators;
    private readonly TimelinePlayer _timelines;

    public AnimatorKind(AnimatorTable animators, TimelinePlayer timelines)
        : base(Key, 30)
    {
        _animators = animators;
        _timelines = timelines;
        SetStart("{ \"actor\": \"\" }");
        SetFiles("actor", new string[] { ActorFile.Extension });
        SetFiles("setup", new string[] { PoseGraphFile.Extension });
        SetFiles("skeleton", new string[] { SkeletonFile.Extension });
    }

    public override bool IsSaved
    {
        get
        {
            return true;
        }
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            JsonElement row = data[i];
            if (row.ValueKind != JsonValueKind.Object)
            {
                context.Problem(i, "its animator is not an object.");
                continue;
            }

            AnimatorDescription description = ReadDescription(row);
            if (description.Actor.Length == 0 && description.Model.Length == 0)
            {
                context.Problem(i, "its animator names no actor and no model.");
                continue;
            }

            _animators.Add(entities[i], description);
            JsonElement parameters;
            if (row.TryGetProperty("parameters"u8, out parameters) && parameters.ValueKind == JsonValueKind.Object)
            {
                foreach (JsonProperty parameter in parameters.EnumerateObject())
                {
                    if (parameter.Value.ValueKind == JsonValueKind.Number)
                    {
                        _animators.SetParameter(entities[i], parameter.Name, parameter.Value.GetSingle());
                    }
                }
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        AnimatorDescription description = _animators.GetDescription(entity);
        writer.WriteStartObject();
        writer.WriteString("actor", description.Actor);
        writer.WriteString("setup", description.Setup);
        writer.WriteString("skeleton", description.Skeleton);
        writer.WriteString("model", description.Model);
        writer.WriteStartObject("plays");
        foreach (KeyValuePair<string, string> pair in description.Plays)
        {
            writer.WriteString(pair.Key, pair.Value);
        }

        writer.WriteEndObject();
        writer.WriteStartArray("motions");
        for (int i = 0; i < description.Motions.Count; i++)
        {
            writer.WriteStringValue(description.Motions[i]);
        }

        writer.WriteEndArray();
        writer.WriteNumber("fade", description.Fade);
        writer.WriteNumber("speed", description.Speed);
        writer.WriteBoolean("measureMotion", description.MeasureMotion);
        Dictionary<string, float> parameters = _animators.GetParameters(entity);
        writer.WriteStartObject("parameters");
        foreach (KeyValuePair<string, float> pair in parameters)
        {
            writer.WriteNumber(pair.Key, pair.Value);
        }

        writer.WriteEndObject();
        writer.WriteEndObject();
    }

    public override bool Has(Entity entity)
    {
        return _animators.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _animators.Remove(entity);
    }

    // The Animation Manager forgets destroyed entities in all its parts at once.
    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
    }

    public override void Save(ReadOnlySpan<Entity> entities, EntityNames names, SaveWriter writer)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            Entity entity = entities[i];
            if (!_animators.Has(entity))
            {
                continue;
            }

            Dictionary<string, float> parameters = _animators.GetParameters(entity);
            Dictionary<string, AnimationTarget> targets = _animators.GetTargets(entity);
            SavedAnimation? saved = _animators.Save(entity);
            SavedTimeline? timeline = _timelines.Save(entity);
            if (saved is null && timeline is null && parameters.Count == 0 && targets.Count == 0)
            {
                continue;
            }

            writer.Write(names.GetId(entity));
            int block = writer.BeginBlock();
            WriteParameters(writer, parameters);
            WriteTargets(writer, targets);
            WriteAnimation(writer, saved);
            WriteTimeline(writer, timeline);
            writer.EndBlock(block);
        }
    }

    public override void Load(ReadOnlySpan<Entity> entities, EntityNames names, ref SaveReader reader)
    {
        while (!reader.IsAtEnd)
        {
            EntityId id = reader.ReadId();
            SaveReader block = reader.ReadBlock();
            Entity entity = names.Find(id);
            if (entity.IsNone || !_animators.Has(entity))
            {
                continue;
            }

            _animators.GetParameters(entity).Clear();
            _animators.GetTargets(entity).Clear();
            int parameters = block.ReadInt();
            for (int p = 0; p < parameters; p++)
            {
                string name = block.ReadText();
                _animators.SetParameter(entity, name, block.ReadNumber());
            }

            int targets = block.ReadInt();
            for (int t = 0; t < targets; t++)
            {
                string name = block.ReadText();
                AnimationTarget target = ReadTarget(ref block);
                _animators.SetTarget(entity, name, in target);
            }

            SavedAnimation? saved = ReadAnimation(ref block);
            SavedTimeline? timeline = ReadTimeline(ref block);
            if (saved is not null)
            {
                _animators.Restore(entity, saved);
            }

            if (timeline is not null)
            {
                _timelines.Restore(entity, timeline);
            }
        }
    }

    private static AnimatorDescription ReadDescription(JsonElement row)
    {
        AnimatorDescription description = new AnimatorDescription();
        description.Actor = AnimationScenes.ReadText(row, "actor"u8, "");
        description.Setup = AnimationScenes.ReadText(row, "setup"u8, "");
        description.Skeleton = AnimationScenes.ReadText(row, "skeleton"u8, "");
        description.Model = AnimationScenes.ReadText(row, "model"u8, "");
        description.Fade = AnimationScenes.ReadNumber(row, "fade"u8, description.Fade);
        description.Speed = AnimationScenes.ReadNumber(row, "speed"u8, description.Speed);
        description.MeasureMotion = AnimationScenes.ReadSwitch(row, "measureMotion"u8, description.MeasureMotion);
        JsonElement plays;
        if (row.TryGetProperty("plays"u8, out plays) && plays.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty play in plays.EnumerateObject())
            {
                if (play.Value.ValueKind == JsonValueKind.String)
                {
                    description.Plays[play.Name] = play.Value.GetString()!;
                }
            }
        }

        JsonElement motions;
        if (row.TryGetProperty("motions"u8, out motions) && motions.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement motion in motions.EnumerateArray())
            {
                if (motion.ValueKind == JsonValueKind.String)
                {
                    description.Motions.Add(motion.GetString()!);
                }
            }
        }

        return description;
    }

    private static void WriteParameters(SaveWriter writer, Dictionary<string, float> parameters)
    {
        writer.Write(parameters.Count);
        foreach (KeyValuePair<string, float> pair in parameters)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value);
        }
    }

    private static void WriteTargets(SaveWriter writer, Dictionary<string, AnimationTarget> targets)
    {
        writer.Write(targets.Count);
        foreach (KeyValuePair<string, AnimationTarget> pair in targets)
        {
            AnimationTarget target = pair.Value;
            writer.Write(pair.Key);
            writer.Write(target.Position.X);
            writer.Write(target.Position.Y);
            writer.Write(target.Position.Z);
            writer.Write(target.Rotation.X);
            writer.Write(target.Rotation.Y);
            writer.Write(target.Rotation.Z);
            writer.Write(target.Rotation.W);
            writer.Write(target.HasRotation);
            writer.Write(target.Weight);
        }
    }

    private static AnimationTarget ReadTarget(ref SaveReader reader)
    {
        Vector3 position = new Vector3(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
        Quaternion rotation = new Quaternion(reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber(), reader.ReadNumber());
        bool hasRotation = reader.ReadBool();
        float weight = reader.ReadNumber();
        return new AnimationTarget(position, rotation, hasRotation, weight);
    }

    private static void WriteAnimation(SaveWriter writer, SavedAnimation? saved)
    {
        writer.Write(saved is not null);
        if (saved is null)
        {
            return;
        }

        writer.Write(saved.Scopes.Count);
        foreach (KeyValuePair<string, SavedPlay> pair in saved.Scopes)
        {
            SavedPlay play = pair.Value;
            writer.Write(pair.Key);
            writer.Write(play.Plays);
            writer.Write(play.Time);
            writer.Write(play.Phase);
            writer.Write(play.Held);
        }

        LogicSnapshot? logic = saved.Logic;
        writer.Write(logic is not null);
        if (logic is null)
        {
            return;
        }

        writer.Write(logic.Machines.Count);
        foreach (KeyValuePair<string, MachineSnapshot> pair in logic.Machines)
        {
            MachineSnapshot machine = pair.Value;
            writer.Write(pair.Key);
            writer.Write(machine.State);
            writer.Write(machine.Time);
            writer.Write(machine.Held.Length);
            for (int i = 0; i < machine.Held.Length; i++)
            {
                writer.Write(machine.Held[i]);
            }

            writer.Write(machine.Entry);
            writer.Write(machine.Playing);
            writer.Write(machine.InTransition);
        }

        writer.Write(logic.Bound.Count);
        foreach (KeyValuePair<string, float> pair in logic.Bound)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value);
        }
    }

    private static SavedAnimation? ReadAnimation(ref SaveReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        SavedAnimation saved = new SavedAnimation();
        int scopes = reader.ReadInt();
        for (int i = 0; i < scopes; i++)
        {
            string scope = reader.ReadText();
            string plays = reader.ReadText();
            float time = reader.ReadNumber();
            float phase = reader.ReadNumber();
            bool held = reader.ReadBool();
            saved.Scopes[scope] = new SavedPlay(plays, time, phase, held);
        }

        if (!reader.ReadBool())
        {
            return saved;
        }

        Dictionary<string, MachineSnapshot> machines = new Dictionary<string, MachineSnapshot>(StringComparer.Ordinal);
        int machineCount = reader.ReadInt();
        for (int i = 0; i < machineCount; i++)
        {
            string name = reader.ReadText();
            string state = reader.ReadText();
            float time = reader.ReadNumber();
            float[] held = new float[reader.ReadInt()];
            for (int h = 0; h < held.Length; h++)
            {
                held[h] = reader.ReadNumber();
            }

            string entry = reader.ReadText();
            string playing = reader.ReadText();
            bool inTransition = reader.ReadBool();
            machines[name] = new MachineSnapshot(state, time, held, entry, playing, inTransition);
        }

        Dictionary<string, float> bound = new Dictionary<string, float>(StringComparer.Ordinal);
        int boundCount = reader.ReadInt();
        for (int i = 0; i < boundCount; i++)
        {
            string name = reader.ReadText();
            bound[name] = reader.ReadNumber();
        }

        saved.Logic = new LogicSnapshot(machines, bound);
        return saved;
    }

    private static void WriteTimeline(SaveWriter writer, SavedTimeline? timeline)
    {
        writer.Write(timeline is not null);
        if (timeline is null)
        {
            return;
        }

        writer.Write(timeline.Timeline);
        writer.Write(timeline.Time);
        writer.Write(timeline.Bindings.Count);
        foreach (KeyValuePair<string, string> pair in timeline.Bindings)
        {
            writer.Write(pair.Key);
            writer.Write(pair.Value);
        }
    }

    private static SavedTimeline? ReadTimeline(ref SaveReader reader)
    {
        if (!reader.ReadBool())
        {
            return null;
        }

        SavedTimeline timeline = new SavedTimeline();
        timeline.Timeline = reader.ReadText();
        timeline.Time = reader.ReadNumber();
        int bindings = reader.ReadInt();
        for (int i = 0; i < bindings; i++)
        {
            string name = reader.ReadText();
            timeline.Bindings[name] = reader.ReadText();
        }

        return timeline;
    }
}
