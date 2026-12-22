using System;
using System.Collections.Generic;
using System.Text.Json;
using Straylight.Extensions.Gameplay.Architect.Plans;
using Straylight.Framework.Entities;
using Straylight.Framework.Scenes;

namespace Straylight.Extensions.Gameplay.Architect;

/// <summary>
/// Buildings in scene files: <c>"building": { ...the plan, see <see cref="PlanJson"/>... }</c>. Read after fittings, which its
/// openings name, and before solids, bodies and joints, so a fitting stands in its opening before its leaf's body and hinge are made.
/// </summary>
public sealed class BuildingKind : ComponentKind
{
    public const string Key = "building";

    /// <summary>A room of six metres by four: four outside walls, as a new building starts in tools.</summary>
    public const string Start = "{ \"wall\": 0.3, \"floor\": 0.2, \"storeys\": [ { \"level\": 0, \"height\": 3, " +
        "\"corners\": [ { \"id\": 1, \"x\": 0, \"z\": 0 }, { \"id\": 2, \"x\": 6, \"z\": 0 }, { \"id\": 3, \"x\": 6, \"z\": 4 }, { \"id\": 4, \"x\": 0, \"z\": 4 } ], " +
        "\"walls\": [ { \"id\": 5, \"from\": 1, \"to\": 2, \"outside\": true }, { \"id\": 6, \"from\": 2, \"to\": 3, \"outside\": true }, " +
        "{ \"id\": 7, \"from\": 3, \"to\": 4, \"outside\": true }, { \"id\": 8, \"from\": 4, \"to\": 1, \"outside\": true } ], " +
        "\"openings\": [], \"rooms\": [ { \"name\": \"Room\", \"x\": 3, \"z\": 2 } ] } ] }";

    private readonly BuildingTable _buildings;
    private readonly List<string> _problems = new List<string>();
    private readonly List<Entity> _fittings = new List<Entity>();

    public BuildingKind(BuildingTable buildings)
        : base(Key, 8)
    {
        BelongsToWorld = true;
        _buildings = buildings;
        SetFiles("material", new string[] { ".slmat" });
        SetStart(Start);
    }

    public override void Read(ReadOnlySpan<Entity> entities, ReadOnlySpan<JsonElement> data, SceneContext context)
    {
        for (int i = 0; i < entities.Length; i++)
        {
            BuildingPlan plan;
            string problem;
            if (!PlanJson.TryRead(data[i], out plan, out problem))
            {
                context.Problem(i, problem);
                continue;
            }

            _fittings.Clear();
            for (int s = 0; s < plan.Storeys.Count; s++)
            {
                List<PlanOpening> openings = plan.Storeys[s].Openings;
                for (int o = 0; o < openings.Count; o++)
                {
                    Entity fitting = context.Resolve(i, openings[o].Fitting);
                    if (!openings[o].Fitting.IsNone && fitting.IsNone)
                    {
                        context.Problem(i, "its opening " + openings[o].Id + " names the fitting " + openings[o].Fitting + ", which is nowhere.");
                    }

                    _fittings.Add(fitting);
                }
            }

            _problems.Clear();
            Entity[] fittings = _fittings.ToArray();
            _buildings.Add(entities[i], plan, fittings, _problems);
            for (int p = 0; p < _problems.Count; p++)
            {
                context.Problem(i, _problems[p]);
            }
        }
    }

    public override void Write(Entity entity, Utf8JsonWriter writer)
    {
        BuildingPlan plan = _buildings.GetPlan(entity);
        PlanJson.Write(writer, plan);
    }

    public override bool Has(Entity entity)
    {
        return _buildings.Has(entity);
    }

    public override void Remove(Entity entity)
    {
        _buildings.Remove(entity);
    }

    public override void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        _buildings.RemoveDestroyed(destroyed);
    }
}
