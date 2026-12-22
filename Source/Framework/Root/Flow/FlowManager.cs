using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Entities;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;

namespace Straylight.Framework.Flow;

/// <summary>
/// Runs flow graphs: logic about the story (a quest's steps, a cutscene's order) as nodes joined by links. A run takes its turns in
/// <see cref="Update"/>, after the facts and tags published what changed; a waiting node is asked again only when what it waits on
/// changed. The root declares <c>start</c>, <c>end</c>, <c>wait</c>, <c>waitFor</c>, <c>branch</c> and <c>applyEffects</c>; the
/// parts and kits that know what other nodes do declare those.
/// </summary>
public sealed class FlowManager
{
    public const string Extension = ".slflow";

    public readonly FlowNodeTypes Nodes = new FlowNodeTypes();

    private readonly RuleTypes _rules;
    private readonly FactDatabase _facts;
    private readonly TagTable _entityTags;
    private readonly RuleChanges _ruleChanges;
    private readonly EntityManager _entities;
    private readonly EntityNames _names;
    private readonly ResourceManager _resources;
    private readonly LogCategory _log;
    private readonly List<FlowRun> _running = new List<FlowRun>();
    private FlowRun[] _runs = new FlowRun[8];
    private FlowRun[] _done = new FlowRun[8];
    private int _doneCount;
    private double _now;
    private long _seen;

    public FlowManager(
        TagRegistry tags,
        RuleTypes rules,
        FactDatabase facts,
        TagTable entityTags,
        RuleChanges ruleChanges,
        EntityManager entities,
        EntityNames names,
        ResourceManager resources,
        LogCategory log)
    {
        _rules = rules;
        _facts = facts;
        _entityTags = entityTags;
        _ruleChanges = ruleChanges;
        _entities = entities;
        _names = names;
        _resources = resources;
        _log = log;
        Nodes.Register("start", ReadStart);
        Nodes.Register("end", ReadEnd);
        Nodes.Register("wait", WaitNode.Read);
        Nodes.Register("waitFor", ReadWaitFor);
        Nodes.Register("branch", ReadBranch, new string[] { "true", "false" });
        Nodes.Register("applyEffects", ReadApplyEffects);
        Nodes.SetStart("wait", "{ \"seconds\": 1 }");
        Nodes.SetStart("waitFor", "{ \"conditions\": [] }");
        Nodes.SetStart("branch", "{ \"conditions\": [] }");
        Nodes.SetStart("applyEffects", "{ \"effects\": [] }");
        FlowGraphLoader loader = new FlowGraphLoader(Nodes);
        resources.Register(ResourceType.Binary<FlowGraph>("flow", loader, new string[] { Extension }));
    }

    /// <summary>The runs going, in the order they started.</summary>
    public ReadOnlySpan<FlowRun> Running
    {
        get
        {
            return System.Runtime.InteropServices.CollectionsMarshal.AsSpan(_running);
        }
    }

    /// <summary>The runs that finished in the last update.</summary>
    public ReadOnlySpan<FlowRun> Finished
    {
        get
        {
            return new ReadOnlySpan<FlowRun>(_done, 0, _doneCount);
        }
    }

    /// <summary>The graph of a path, read once and kept; a missing or broken file throws <see cref="ResourceException"/>.</summary>
    public FlowGraph Load(string path)
    {
        return _resources.Load<FlowGraph>(path);
    }

    /// <summary>The graph of a path as <see cref="Load"/>; false, with what is wrong, for a missing or broken file.</summary>
    public bool TryLoad(string path, [NotNullWhen(true)] out FlowGraph? graph, out string problem)
    {
        problem = string.Empty;
        try
        {
            graph = Load(path);
            return true;
        }
        catch (ResourceException exception)
        {
            graph = null;
            problem = exception.Message;
            return false;
        }
    }

    /// <summary>A context about whom a run is, over the root's facts and tags.</summary>
    public RuleContext CreateContext(Entity instigator, Entity target)
    {
        return new RuleContext(instigator, target, _facts, _entityTags, _entities);
    }

    /// <summary>A run of the graph, at its start node, which takes its first turn at the next update.</summary>
    public FlowRun Start(FlowGraph graph, in RuleContext context)
    {
        FlowRun run = new FlowRun(this, graph, context);
        run.Begin();
        _running.Add(run);
        return run;
    }

    /// <summary>
    /// Ends the run at once: every live node leaves. Asked in the turn of one of its own nodes, as by an effect, its nodes leave once
    /// that turn is done.
    /// </summary>
    public void Stop(FlowRun run)
    {
        run.Finish();
        _running.Remove(run);
    }

    /// <summary>Once a frame, after the facts and tags were updated: every run takes its turns, and the finished ones are listed.</summary>
    public void Update(float seconds)
    {
        _now += seconds;
        for (int i = 0; i < _doneCount; i++)
        {
            _done[i] = null!;
        }

        _doneCount = 0;
        long number = _ruleChanges.Number;
        bool changed = number != _seen;
        _seen = number;
        int count = _running.Count;
        if (_runs.Length < count)
        {
            Array.Resize(ref _runs, Math.Max(count, _runs.Length * 2));
        }

        _running.CopyTo(_runs);
        for (int i = 0; i < count; i++)
        {
            _runs[i].Step(seconds, changed, _now);
        }

        for (int i = _running.Count - 1; i >= 0; i--)
        {
            FlowRun run = _running[i];
            if (!run.IsFinished)
            {
                continue;
            }

            _running.RemoveAt(i);
            if (_doneCount == _done.Length)
            {
                Array.Resize(ref _done, _doneCount * 2);
            }

            _done[_doneCount] = run;
            _doneCount++;
        }

        Array.Reverse(_done, 0, _doneCount);
        Array.Clear(_runs, 0, count);
    }

    internal void WarnLoop(FlowRun run)
    {
        _log.Write(LogLevel.Warning, run.Graph.Path + ": more than " + FlowRun.MaxSteps + " nodes in one frame, a loop of nodes that never wait; the run goes on next frame.");
    }

    internal void SaveState(SaveWriter writer)
    {
        writer.Write(_running.Count);
        for (int i = 0; i < _running.Count; i++)
        {
            FlowRun run = _running[i];
            writer.Write(run.Graph.Path);
            writer.Write(_names.GetId(run.Context.Instigator));
            writer.Write(_names.GetId(run.Context.Target));
            writer.Write(run.LiveCount);
            for (int slot = 0; slot < run.LiveCount; slot++)
            {
                FlowNode node = run.Graph.Nodes[run.GetLiveNode(slot)];
                writer.Write(node.Id);
                writer.Write(run.GetSeconds(slot));
                writer.Write((ulong)run.GetState(slot));
                writer.Write((float)(run.GetWake(slot) - _now));
                writer.Write(run.IsFresh(slot));
            }
        }
    }

    internal void LoadState(ref SaveReader reader)
    {
        StopAll();
        int count = reader.ReadInt();
        for (int i = 0; i < count; i++)
        {
            string path = reader.ReadText();
            EntityId instigator = reader.ReadId();
            EntityId target = reader.ReadId();
            int live = reader.ReadInt();
            FlowGraph? graph;
            string? problem;
            bool found = _resources.TryLoad(path, out graph, out problem);
            if (!found)
            {
                _log.Write(LogLevel.Warning, "A saved flow was not run again: " + problem);
            }

            FlowRun? run = null;
            if (found)
            {
                Entity instigatorEntity = _names.Find(instigator);
                Entity targetEntity = _names.Find(target);
                RuleContext context = CreateContext(instigatorEntity, targetEntity);
                run = new FlowRun(this, graph!, context);
                _running.Add(run);
            }

            for (int slot = 0; slot < live; slot++)
            {
                string id = reader.ReadText();
                float seconds = reader.ReadNumber();
                long state = (long)reader.ReadLong();
                float wakeIn = reader.ReadNumber();
                bool fresh = reader.ReadBool();
                FlowNode? node = graph?.Find(id);
                if (run is not null && node is not null)
                {
                    run.Restore(node.Index, seconds, state, _now + wakeIn, fresh);
                }
                else if (run is not null)
                {
                    _log.Write(LogLevel.Error, path + ": a save stood at the node '" + id + "', which is gone; list the id in \"was\" of the node that took its place.");
                }
            }

            if (run is not null && run.LiveCount == 0)
            {
                run.IsLost = true;
            }
        }
    }

    internal void StopAll()
    {
        for (int i = 0; i < _running.Count; i++)
        {
            _running[i].Finish();
        }

        _running.Clear();
    }

    private FlowNode ReadStart(FieldReader fields)
    {
        return new StartNode();
    }

    private FlowNode ReadEnd(FieldReader fields)
    {
        return new EndNode();
    }

    private FlowNode ReadWaitFor(FieldReader fields)
    {
        WaitForNode node = new WaitForNode();
        node.Conditions = ReadConditions(fields);
        return node;
    }

    private FlowNode ReadBranch(FieldReader fields)
    {
        BranchNode node = new BranchNode();
        node.Conditions = ReadConditions(fields);
        return node;
    }

    private FlowNode ReadApplyEffects(FieldReader fields)
    {
        ApplyEffectsNode node = new ApplyEffectsNode();
        JsonElement effects;
        if (fields.TryGet("effects"u8, out effects))
        {
            node.Effects = _rules.ReadEffects(effects);
        }

        return node;
    }

    private ConditionSet ReadConditions(FieldReader fields)
    {
        JsonElement conditions;
        if (fields.TryGet("conditions"u8, out conditions))
        {
            return _rules.ReadConditions(conditions);
        }

        return ConditionSet.Empty;
    }
}
