using System;
using Straylight.Engine.Services.Logging;
using Straylight.Engine.Services.Time;
using Straylight.Engine.Threads;
using Straylight.Framework.Behaviour;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Navigation.Perception;
using Straylight.Framework.Physics;
using Straylight.Framework.Reading;
using Straylight.Framework.Rules;

namespace Straylight.Framework.Navigation;

/// <summary>
/// How things get about and what they notice: the walkable ground and the ways over it, movers that walk them or are steered, a grid
/// for asking what is near, and sight and hearing. It reads the physics world (its surfaces, its rays) and moves kinematic bodies;
/// nothing below it calls it. It declares the scene kinds <c>mover</c>, <c>perceiver</c> and <c>perceivable</c> and the state tree
/// tasks <c>moveTo</c>, <c>face</c> and <c>stop</c>.
/// </summary>
public sealed class NavigationManager
{
    public readonly NavigationOptions Options;
    public readonly TransformManager Transforms;
    public readonly PathFinder Paths;
    public readonly NavigationAreas Areas;
    public readonly NavigationLinks Links;
    public readonly MoverTable Movers;
    public readonly ProximityGrid Proximity;
    public readonly PerceptionTable Perception;

    private readonly TagRegistry _tags;
    private NavigationStatistics _statistics;

    public NavigationManager(TransformManager transforms, ComponentKinds kinds, BehaviourTaskTypes tasks, TagRegistry tags, PhysicsManager physics, ThreadManager threads, NavigationOptions options, LogCategory log)
    {
        Options = options;
        Transforms = transforms;
        Paths = new PathFinder(physics, threads, options, log);
        Areas = Paths.Areas;
        Links = Paths.Links;
        Movers = new MoverTable(transforms, physics, Paths, options);
        Proximity = new ProximityGrid(transforms, tags, ProximityGrid.DefaultCellSize);
        Perception = new PerceptionTable(transforms, physics, tags, Proximity, ProximityGrid.DefaultCellSize);
        kinds.Register(new MoverKind(Movers));
        kinds.Register(new PerceiverKind(Perception, tags));
        kinds.Register(new PerceivableKind(Perception, tags));
        _tags = tags;
        tasks.Register("moveTo", ReadMoveTo);
        tasks.Register("face", ReadFace);
        tasks.Register("stop", ReadStop);
    }

    public NavigationStatistics Statistics
    {
        get
        {
            return _statistics;
        }
    }

    /// <summary>The ground built where it changed, ways found for the movers told to go, movers moved, the grid read again, senses run at their own intervals.</summary>
    public void Update(float seconds)
    {
        long start = TimeManager.GetTimestamp();
        Paths.Update(seconds);
        Movers.Update(seconds);
        Proximity.Update();
        Perception.Update(seconds);
        long end = TimeManager.GetTimestamp();
        _statistics.Tiles = Paths.TileCount;
        _statistics.Polygons = Paths.PolygonCount;
        _statistics.TilesBuilt = Paths.BuiltLastUpdate;
        _statistics.TilesWaiting = Paths.WaitingTiles;
        _statistics.BuildMilliseconds = Paths.BuildMilliseconds;
        _statistics.Paths = Paths.Searches;
        _statistics.PathMilliseconds = Paths.SearchMilliseconds;
        _statistics.PathsWaiting = Movers.Waiting;
        _statistics.Movers = Movers.Count;
        _statistics.Moving = Movers.Moving;
        _statistics.Perceivers = Perception.PerceiverCount;
        _statistics.Looks = Perception.Looks;
        _statistics.UpdateMilliseconds = TimeManager.GetMilliseconds(start, end);
    }

    /// <summary>Forgets the destroyed entities in every part: senses first (those seeing one lose it), then movers, then the grid and the covers.</summary>
    public void RemoveDestroyed(ReadOnlySpan<Entity> destroyed)
    {
        Perception.RemoveDestroyed(destroyed);
        Movers.RemoveDestroyed(destroyed);
        Proximity.RemoveDestroyed(destroyed);
        Areas.RemoveDestroyed(destroyed);
        Links.RemoveDestroyed(destroyed);
    }

    private BehaviourTask ReadMoveTo(FieldReader fields)
    {
        return MoveToTask.Read(this, _tags, fields);
    }

    private BehaviourTask ReadFace(FieldReader fields)
    {
        return FaceTask.Read(this, _tags, fields);
    }

    private BehaviourTask ReadStop(FieldReader fields)
    {
        return new StopTask(this);
    }
}
