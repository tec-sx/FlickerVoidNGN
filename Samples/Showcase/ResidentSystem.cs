using System.Collections.Generic;
using System.Numerics;
using Straylight.Extensions.Architect;
using Straylight.Extensions.Architect.Plans;
using Straylight.Extensions.Architect.Seeing;
using Straylight.Extensions.Camera;
using Straylight.Extensions.Props;
using Straylight.Extensions.Vehicles;
using Straylight.Framework;
using Straylight.Framework.Animation.Animators;
using Straylight.Framework.Entities;
using Straylight.Framework.Navigation.Movers;

namespace Straylight.Samples.Showcase;

/// <summary>
/// Seats those who sit and has them look at one another, and sends every other to his next place once he has rested; the paths take him over stairs and lifts by themselves. The houses open
/// over the one whose camera is live.
/// </summary>
public sealed class ResidentSystem : GameSystem
{
    private readonly ResidentKind _kind;
    private readonly TransformManager _transforms;
    private readonly AnimatorTable _animators;
    private readonly PropTable _props;
    private readonly VehicleTable _vehicles;
    private readonly MoverTable _movers;
    private readonly BuildingTable _buildings;
    private readonly BuildingView _view;
    private readonly CameraDirector? _director;

    public ResidentSystem(Game game, ResidentKind kind, PropTable props, VehicleTable vehicles, ArchitectExtension architect, CameraDirector? director)
        : base("residents")
    {
        _kind = kind;
        _transforms = game.Transforms;
        _animators = game.Animation.Animators;
        _props = props;
        _vehicles = vehicles;
        _movers = game.Navigation.Movers;
        _buildings = architect.Buildings;
        _view = architect.View;
        _director = director;
    }

    public override void Update(in FrameTime time)
    {
        Entity viewer = Entity.None;
        List<Resident> residents = _kind.Residents;
        for (int i = 0; i < residents.Count; i++)
        {
            Resident resident = residents[i];
            if (_director is not null && !resident.Camera.IsNone && _director.Live == resident.Camera)
            {
                viewer = resident.Entity;
            }

            if (!resident.HasOpened && _buildings.Has(resident.House))
            {
                resident.HasOpened = true;
                OpenDoors(resident.House);
            }

            if (!resident.Sits.IsNone)
            {
                Sit(resident);
                continue;
            }

            if (resident.Places.Length == 0 || !_movers.Has(resident.Entity) || _movers.IsUnderway(resident.Entity))
            {
                continue;
            }

            resident.Rested += time.Seconds;
            if (resident.Rested < resident.RestSeconds)
            {
                continue;
            }

            Vector3 place = resident.Places[resident.Next];
            _movers.MoveTo(resident.Entity, place, false);
            resident.Rested = 0;
            resident.Next = (resident.Next + 1) % resident.Places.Length;
        }

        _view.Viewer = viewer;
    }

    private void Sit(Resident resident)
    {
        Vector3 near = _transforms.GetWorldPosition(resident.Entity);
        if (!resident.HasSat && _vehicles.Has(resident.Sits))
        {
            int seat = _vehicles.Seats.FindFreeSeat(resident.Sits, near);
            resident.HasSat = seat >= 0 && _vehicles.Seats.Seat(resident.Sits, seat, resident.Entity);
        }
        else if (!resident.HasSat && _props.Has(resident.Sits))
        {
            int seat = _props.Seats.FindFreeSeat(resident.Sits, near, resident.Entity);
            resident.HasSat = seat >= 0 && _props.Seats.Seat(resident.Entity, resident.Sits, seat);
        }

        Vector3 head;
        if (_animators.Has(resident.Entity) && _animators.Has(resident.Looks) && _animators.TryGetJoint(resident.Looks, "head", out head, out _))
        {
            AnimationTarget target = AnimationTarget.At(head);
            _animators.SetTarget(resident.Entity, AnimationTargets.Look, in target);
        }
    }

    private void OpenDoors(Entity house)
    {
        BuildingPlan plan = _buildings.GetPlan(house);
        for (int s = 0; s < plan.Storeys.Count; s++)
        {
            List<PlanOpening> openings = plan.Storeys[s].Openings;
            for (int i = 0; i < openings.Count; i++)
            {
                if (openings[i].Door is not null)
                {
                    _buildings.OpenDoor(house, openings[i].Id, true);
                }
            }
        }
    }
}
