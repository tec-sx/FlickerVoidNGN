using System;
using System.Collections.Generic;
using System.Numerics;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Architect.Making;
using Straylight.Extensions.Architect.Plans;
using Straylight.Framework;
using Straylight.Framework.Audio;
using Straylight.Framework.Entities;
using Straylight.Framework.Events;
using Straylight.Framework.Navigation.Ground;
using Straylight.Framework.Navigation.Movers;
using Straylight.Framework.Physics.Layers;

namespace Straylight.Extensions.Architect.Elevators;

/// <summary>
/// The lifts of the loaded buildings and how they run. A lift is called to its stops, goes to them in the way it is going first, opens
/// its landing's doors and its own together, and shuts them only when nobody is in the doorway. Who comes to it on a path
/// (<see cref="NavigationLinks"/>) or is sent by <see cref="Ride"/> waits beside the door, steps in one at a time, rides on the cab's
/// floor, steps out and walks on; what lies loose in the cab rides by lying there. With nobody told to ride it stands as it is: no
/// clock hurries anybody.
/// </summary>
public sealed class ElevatorTable
{
    /// <summary>The seconds its doors take to open or shut.</summary>
    public const float DoorSeconds = 1.2f;

    /// <summary>Metres a second it gains or loses in a second.</summary>
    public const float Acceleration = 1;

    /// <summary>The most people it carries at once.</summary>
    public const int MostRiders = 8;

    /// <summary>The seconds an empty lift stands open before it shuts, which nobody has to wait for.</summary>
    public const float QuietSeconds = 4;

    /// <summary>What a ride costs a path beside its height, in metres: about what waiting for it is worth.</summary>
    public const float RideCost = 6;

    public const string DoorSound = ArchitectExtension.Folder + "Sounds/Lift Door.slsound";
    public const string BellSound = ArchitectExtension.Folder + "Sounds/Lift Bell.slsound";
    public const string HumSound = ArchitectExtension.Folder + "Sounds/Lift Hum.slsound";

    /// <summary>How far before its door one waits for it and steps out to, in metres.</summary>
    public const float LandingOut = 0.7f;

    private const float There = 0.0001f;

    // How near two people stand in the cab, at least and at most, and how far from its walls' outsides.
    private const float LeastApart = 0.45f;
    private const float MostApart = 0.6f;
    private const float FromWall = 0.33f;
    private const float Threshold = 0.4f;
    private const float PitCell = 0.1f;
    private const int WaitingPlaces = 6;

    private static readonly Vector2[] Waiting = new Vector2[]
    {
        new Vector2(0.85f, 0.25f), new Vector2(-0.85f, 0.25f), new Vector2(0.85f, 0.9f), new Vector2(-0.85f, 0.9f), new Vector2(0.3f, 1.3f), new Vector2(-0.3f, 1.3f),
    };

    private readonly Game _game;
    private readonly EventList<ElevatorEvent> _events;
    private readonly List<Elevator> _elevators = new List<Elevator>();
    private readonly List<Elevator> _before = new List<Elevator>();

    internal ElevatorTable(Game game)
    {
        _game = game;
        _events = game.Events.Declare<ElevatorEvent>(this);
    }

    public int Count
    {
        get
        {
            return _elevators.Count;
        }
    }

    public Elevator this[int index]
    {
        get
        {
            return _elevators[index];
        }
    }

    /// <summary>The building's lift of the id in its plan, or null.</summary>
    public Elevator? Find(Entity building, int id)
    {
        return Find(_elevators, building, id);
    }

    /// <summary>The lift and stop a call button or a leaf of a landing's door belongs to; for a part of a cab the lift and the stop it stands at. False for anything else.</summary>
    public bool TryFindStop(Entity entity, out Elevator? elevator, out int stop)
    {
        for (int i = 0; i < _elevators.Count && !entity.IsNone; i++)
        {
            elevator = _elevators[i];
            for (int s = 0; s < elevator.Stops.Length; s++)
            {
                ref ElevatorStop at = ref elevator.Stops[s];
                if (at.Button == entity || at.LeafA == entity || at.LeafB == entity)
                {
                    stop = s;
                    return true;
                }
            }

            if (elevator.Cab == entity || (_game.Transforms.Has(entity) && _game.Transforms.GetParent(entity) == elevator.Cab))
            {
                stop = elevator.Stop;
                return true;
            }
        }

        elevator = null;
        stop = -1;
        return false;
    }

    /// <summary>Calls the lift to the stop: it comes, opens and stands there. A lift or a stop that is off takes no call.</summary>
    public void Call(Elevator elevator, int stop)
    {
        if (!elevator.IsEnabled || elevator.Stops[stop].IsShut || elevator.IsCalled(stop))
        {
            return;
        }

        elevator.Calls |= 1u << stop;
        Tell(ElevatorEventType.Called, elevator, stop, Entity.None);
    }

    /// <summary>
    /// Sends somebody by the lift from one stop to another, wherever they stand: to the door, in, there and out, where they stay. For
    /// who rides already the first stop does not matter, so they may think again on the way. False when it is off or takes no such ride.
    /// </summary>
    public bool Ride(Elevator elevator, Entity who, int from, int to)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!elevator.IsEnabled || !movers.Has(who) || elevator.Stops[to].IsShut)
        {
            return false;
        }

        Vector3 there = elevator.Stops[to].Landing;
        int at = elevator.FindRider(who);
        if (at >= 0 && elevator.Riders[at].Stage != RiderStageType.Coming)
        {
            movers.MoveTo(who, there, false);
            return true;
        }

        if (from == to || elevator.Stops[from].IsShut)
        {
            return false;
        }

        if (at >= 0)
        {
            elevator.Riders.RemoveAt(at);
        }

        ElevatorRider rider = new ElevatorRider();
        rider.Who = who;
        rider.From = from;
        rider.To = to;
        rider.Stage = RiderStageType.Coming;
        rider.Goal = elevator.Stops[from].Landing;
        movers.MoveTo(who, rider.Goal, false);
        elevator.Riders.Add(rider);
        return true;
    }

    /// <summary>Where a leaf of a door stands in the space of its landing or of its cab, so far open.</summary>
    internal static Transform GetLeafPlace(PlanElevator elevator, bool left, float open, bool cab)
    {
        Transform place = Transform.Identity;
        float slid = open * ((ShaftMaker.GetOpening(elevator) / 2) - 0.01f);
        place.Position = new Vector3(slid, 0, ShaftMaker.GetLeafDepth(elevator, cab));
        if (left)
        {
            place.Position.X = -slid;
            place.Rotation = Quaternion.CreateFromAxisAngle(Vector3.UnitY, MathF.PI);
        }

        return place;
    }

    /// <summary>Begins to place the building's lifts anew; those not placed until <see cref="End"/> go.</summary>
    internal void Begin(Entity building)
    {
        _before.Clear();
        for (int i = _elevators.Count - 1; i >= 0; i--)
        {
            if (_elevators[i].Building == building)
            {
                _before.Add(_elevators[i]);
                _elevators.RemoveAt(i);
            }
        }
    }

    /// <summary>A lift as its plan is now: one that had the same stops goes on with what it was doing, any other stands at the stop it rests at.</summary>
    internal Elevator Place(Entity building, PlanElevator plan, in Transform place, ElevatorStop[] stops, int rests)
    {
        Elevator? elevator = Find(_before, building, plan.Id);
        bool alike = elevator is not null && elevator.Stops.Length == stops.Length && elevator.Plan.Platform == plan.Platform && elevator.Place.Equals(place);
        for (int i = 0; i < stops.Length && alike; i++)
        {
            alike = elevator!.Stops[i].Storey == stops[i].Storey && elevator.Stops[i].Level == stops[i].Level;
            stops[i].IsShut = elevator.Stops[i].IsShut;
        }

        if (elevator is null)
        {
            elevator = new Elevator(building, plan);
        }

        _before.Remove(elevator);
        _elevators.Add(elevator);
        elevator.Plan = plan;
        elevator.Place = place;
        elevator.Stops = stops;
        elevator.IsLinked = false;
        if (!alike)
        {
            LetGo(elevator);
            Rest(elevator, rests);
            elevator.IsPut = false;
        }

        return elevator;
    }

    internal void End(Entity building)
    {
        for (int i = 0; i < _before.Count; i++)
        {
            Forget(_before[i]);
        }

        _before.Clear();
    }

    /// <summary>Forgets the building's lifts; who rides them stands where they are.</summary>
    internal void RemoveAll(Entity building)
    {
        Begin(building);
        End(building);
    }

    /// <summary>Every lift at the stop it rests at, its doors shut, as a game starts.</summary>
    internal void Reset()
    {
        for (int i = 0; i < _elevators.Count; i++)
        {
            Elevator elevator = _elevators[i];
            LetGo(elevator);
            elevator.IsEnabled = true;
            elevator.IsLinked = false;
            for (int s = 0; s < elevator.Stops.Length; s++)
            {
                elevator.Stops[s].IsShut = false;
            }

            Rest(elevator, Math.Max(0, elevator.FindStop(elevator.Plan.Rests)));
            PutParts(elevator);
        }
    }

    internal void Update(float seconds)
    {
        _events.Clear();
        TakeLinked();
        for (int i = 0; i < _elevators.Count; i++)
        {
            Elevator elevator = _elevators[i];
            Stand(elevator);
            if (elevator.Phase == ElevatorPhaseType.Resting && elevator.Calls == 0 && elevator.Riders.Count == 0)
            {
                continue;
            }

            Run(elevator, seconds);
        }
    }

    /// <summary>Puts the cab and the doors where the lift says they are at once, as after a load.</summary>
    internal void PutParts(Elevator elevator)
    {
        FindFoot(elevator);
        if (_game.Physics.HasBody(elevator.Cab))
        {
            _game.Physics.SetPlace(elevator.Cab, elevator.ToWorld(0, elevator.Height, 0), elevator.Turn);
        }

        MoveDoors(elevator, true);
    }

    /// <summary>Lays a rider of a save back in the cab, going where its mover was told to.</summary>
    internal void PutRider(Elevator elevator, Entity who, int from, int to, int place)
    {
        MoverTable movers = _game.Navigation.Movers;
        if (!movers.Has(who))
        {
            return;
        }

        ElevatorRider rider = new ElevatorRider();
        rider.Who = who;
        rider.From = from;
        rider.To = to;
        rider.Place = place;
        rider.Stage = RiderStageType.Riding;
        Vector3 stands = GetCabPlace(elevator, place);
        movers.MoveOff(who, stands, elevator.ToWorld(0, elevator.Height, 10));
        rider.Goal = movers.GetDestination(who);
        elevator.Riders.Add(rider);
    }

    // People whose path came to a lift wait at it from now on.
    private void TakeLinked()
    {
        MoverTable movers = _game.Navigation.Movers;
        ReadOnlySpan<MoverEvent> linked = movers.Linked;
        for (int i = 0; i < linked.Length; i++)
        {
            int link;
            bool back;
            Entity who = linked[i].Entity;
            if (!movers.Has(who) || !movers.TryGetLink(who, out link, out back))
            {
                continue;
            }

            Entity owner = _game.Navigation.Links.GetOwner(link);
            for (int e = 0; e < _elevators.Count; e++)
            {
                Elevator elevator = _elevators[e];
                if (elevator.Cab != owner || elevator.FindRider(who) >= 0)
                {
                    continue;
                }

                int stops = _game.Navigation.Links.GetUser(link);
                int low = stops / 16;
                int high = stops % 16;
                Wait(elevator, who, back ? high : low, back ? low : high);
            }
        }
    }

    private void Wait(Elevator elevator, Entity who, int from, int to)
    {
        MoverTable movers = _game.Navigation.Movers;
        ElevatorRider rider = new ElevatorRider();
        rider.Who = who;
        rider.From = from;
        rider.To = to;
        rider.Stage = RiderStageType.Waiting;
        rider.Goal = movers.GetDestination(who);
        rider.Place = -1;
        Vector3 spot = elevator.Stops[from].Landing;
        for (int p = 0; p < WaitingPlaces; p++)
        {
            Vector2 aside = Waiting[p];
            Vector3 beside = elevator.Stops[from].Landing + Vector3.Transform(new Vector3(aside.X, 0, aside.Y), elevator.Turn);
            if (!IsTaken(elevator, from, RiderStageType.Waiting, p) && _game.Navigation.Paths.IsWalkable(beside))
            {
                rider.Place = p;
                spot = beside;
                break;
            }
        }

        movers.MoveOff(who, spot, elevator.ToWorld(0, elevator.Stops[from].Level, 0));
        elevator.Riders.Add(rider);
        Call(elevator, from);
    }

    private static bool IsTaken(Elevator elevator, int stop, RiderStageType stage, int place)
    {
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            ElevatorRider other = elevator.Riders[i];
            bool waits = other.Stage == RiderStageType.Waiting;
            if (other.Place != place || other.Stage == RiderStageType.Coming || waits != (stage == RiderStageType.Waiting))
            {
                continue;
            }

            if (!waits || other.From == stop)
            {
                return true;
            }
        }

        return false;
    }

    // Finds where the building stands now, and makes the lift's ways for paths where they are not there or it moved.
    private void Stand(Elevator elevator)
    {
        Vector3 foot = elevator.Foot;
        Quaternion turn = elevator.Turn;
        FindFoot(elevator);
        if (elevator.IsLinked && foot == elevator.Foot && turn == elevator.Turn)
        {
            return;
        }

        if (!elevator.IsPut)
        {
            elevator.IsPut = true;
            PutParts(elevator);
        }

        elevator.IsLinked = true;
        NavigationLinks links = _game.Navigation.Links;
        links.RemoveAll(elevator.Cab);
        CoverPit(elevator);
        for (int low = 0; low < elevator.Stops.Length && elevator.IsEnabled; low++)
        {
            for (int high = low + 1; high < elevator.Stops.Length; high++)
            {
                ElevatorStop from = elevator.Stops[low];
                ElevatorStop to = elevator.Stops[high];
                if (!from.IsShut && !to.IsShut)
                {
                    float cost = RideCost + to.Level - from.Level;
                    links.Add(elevator.Cab, from.Landing, to.Landing, cost, true, (low * 16) + high);
                }
            }
        }
    }

    private void FindFoot(Elevator elevator)
    {
        Vector3 position;
        Quaternion rotation;
        _game.Transforms.TryGetWorld(elevator.Building, out position, out rotation);
        elevator.Foot = position + Vector3.Transform(elevator.Place.Position, rotation);
        elevator.Turn = rotation * elevator.Place.Rotation;
        float landing = (elevator.Plan.Depth / 2) + ShaftMaker.Wall + LandingOut;
        for (int s = 0; s < elevator.Stops.Length; s++)
        {
            ref ElevatorStop stop = ref elevator.Stops[s];
            stop.Landing = elevator.ToWorld(0, stop.Level, landing);
        }
    }

    // Nobody walks on the bottom of the shaft, though it is a floor as any other.
    private void CoverPit(Elevator elevator)
    {
        float halfX = (elevator.Plan.Width / 2) + ShaftMaker.Wall;
        float halfZ = (elevator.Plan.Depth / 2) + ShaftMaker.Wall;
        float reach = MathF.Sqrt((halfX * halfX) + (halfZ * halfZ));
        NavigationCover cover = new NavigationCover();
        cover.X = elevator.Foot.X - reach;
        cover.Z = elevator.Foot.Z - reach;
        cover.Cell = PitCell;
        cover.Width = (int)MathF.Ceiling(reach * 2 / PitCell);
        cover.Depth = cover.Width;
        cover.DeepKind = NavigationAreas.NoGround;
        float[] heights = new float[cover.Width * cover.Depth];
        Quaternion back = Quaternion.Inverse(elevator.Turn);
        float height = elevator.Foot.Y + elevator.Stops[0].Level + 0.3f;
        for (int i = 0; i < heights.Length; i++)
        {
            Vector3 middle = new Vector3(cover.X + (((i % cover.Width) + 0.5f) * PitCell), elevator.Foot.Y, cover.Z + (((i / cover.Width) + 0.5f) * PitCell));
            Vector3 within = Vector3.Transform(middle - elevator.Foot, back);
            heights[i] = NavigationAreas.NoCover;
            if (MathF.Abs(within.X) < halfX && MathF.Abs(within.Z) < halfZ)
            {
                heights[i] = height;
            }
        }

        _game.Navigation.Areas.Set(elevator.Cab, in cover, heights);
    }

    private void Run(Elevator elevator, float seconds)
    {
        bool busy = Attend(elevator);
        switch (elevator.Phase)
        {
            case ElevatorPhaseType.Resting:
                Leave(elevator);
                break;
            case ElevatorPhaseType.Opening:
                Slide(elevator, seconds, true);
                break;
            case ElevatorPhaseType.Open:
                StandOpen(elevator, seconds, busy);
                break;
            case ElevatorPhaseType.Closing:
                if (busy || elevator.IsCalled(elevator.Stop))
                {
                    Open(elevator);
                }
                else if (IsBlocked(elevator))
                {
                    Tell(ElevatorEventType.Blocked, elevator, elevator.Stop, Entity.None);
                    Open(elevator);
                }
                else
                {
                    Slide(elevator, seconds, false);
                }

                break;
            default:
                Travel(elevator, seconds);
                break;
        }
    }

    // Moves everybody on who takes the lift; true while somebody steps in or out here.
    private bool Attend(Elevator elevator)
    {
        MoverTable movers = _game.Navigation.Movers;
        bool stands = elevator.Phase != ElevatorPhaseType.Moving;
        bool open = elevator.Phase == ElevatorPhaseType.Open;
        bool passing = false;
        bool leaving = false;
        for (int i = elevator.Riders.Count - 1; i >= 0; i--)
        {
            ElevatorRider rider = elevator.Riders[i];
            if (!movers.Has(rider.Who) || !Follow(elevator, ref rider))
            {
                elevator.Riders.RemoveAt(i);
                continue;
            }

            elevator.Riders[i] = rider;
            passing |= rider.IsPassing;
            leaving |= rider.Stage == RiderStageType.Leaving || (rider.Stage == RiderStageType.Riding && stands && rider.To == elevator.Stop);
        }

        bool busy = false;
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            ElevatorRider rider = elevator.Riders[i];
            switch (rider.Stage)
            {
                case RiderStageType.Waiting:
                    if (!elevator.IsEnabled || elevator.Stops[rider.From].IsShut)
                    {
                        break;
                    }

                    int place;
                    if (!stands || rider.From != elevator.Stop)
                    {
                        Call(elevator, rider.From);
                    }
                    else if (TryFindPlace(elevator, out place))
                    {
                        busy = true;
                        if (elevator.Phase == ElevatorPhaseType.Resting)
                        {
                            Call(elevator, rider.From);
                        }

                        if (open && !passing && !leaving)
                        {
                            rider.Stage = RiderStageType.Boarding;
                            rider.Place = place;
                            passing = true;
                            Pass(elevator, ref rider);
                        }
                    }

                    break;
                case RiderStageType.Boarding:
                    busy = true;
                    if (!movers.HasReached(rider.Who))
                    {
                        break;
                    }

                    if (rider.IsPassing)
                    {
                        rider.IsPassing = false;
                        movers.MoveOff(rider.Who, GetCabPlace(elevator, rider.Place), elevator.ToWorld(0, elevator.Height, 10));
                        break;
                    }

                    rider.Stage = RiderStageType.Riding;
                    Tell(ElevatorEventType.SteppedIn, elevator, elevator.Stop, rider.Who);
                    break;
                case RiderStageType.Riding:
                    if (!stands || rider.To != elevator.Stop)
                    {
                        if (!elevator.IsEnabled && stands)
                        {
                            rider.To = elevator.Stop;
                        }

                        Call(elevator, rider.To);
                        break;
                    }

                    busy = true;
                    if (elevator.Phase == ElevatorPhaseType.Resting)
                    {
                        Open(elevator);
                    }

                    if (open && !passing)
                    {
                        rider.Stage = RiderStageType.Leaving;
                        passing = true;
                        Pass(elevator, ref rider);
                    }

                    break;
                case RiderStageType.Leaving:
                    busy = true;
                    if (!movers.HasReached(rider.Who))
                    {
                        break;
                    }

                    if (rider.IsPassing)
                    {
                        rider.IsPassing = false;
                        movers.MoveOff(rider.Who, elevator.Stops[elevator.Stop].Landing, elevator.ToWorld(0, elevator.Height, 10));
                        break;
                    }

                    movers.PutDown(rider.Who);
                    Tell(ElevatorEventType.SteppedOut, elevator, elevator.Stop, rider.Who);
                    elevator.Riders.RemoveAt(i);
                    i--;
                    continue;
                default:
                    break;
            }

            elevator.Riders[i] = rider;
        }

        return busy;
    }

    // Who comes, waits or rides may be told something else: false once the lift has nothing more to do with them.
    private bool Follow(Elevator elevator, ref ElevatorRider rider)
    {
        MoverTable movers = _game.Navigation.Movers;
        MoverStateType state = movers.GetState(rider.Who);
        Vector3 goal = movers.GetDestination(rider.Who);
        if (rider.Stage == RiderStageType.Coming)
        {
            if (state == MoverStateType.Idle && Vector3.DistanceSquared(movers.GetGround(rider.Who), rider.Goal) < 1)
            {
                Vector3 there = elevator.Stops[rider.To].Landing;
                movers.MoveTo(rider.Who, there, false);
                Wait(elevator, rider.Who, rider.From, rider.To);
                return false;
            }

            return movers.IsUnderway(rider.Who) && goal == rider.Goal;
        }

        if (state != MoverStateType.Off)
        {
            return false;
        }

        bool changed = goal != rider.Goal || !movers.IsBound(rider.Who);
        if (rider.Stage == RiderStageType.Waiting)
        {
            bool runs = elevator.IsEnabled && !elevator.Stops[rider.From].IsShut && !elevator.Stops[rider.To].IsShut;
            if (changed || !runs)
            {
                movers.PutDown(rider.Who);
                return false;
            }

            return true;
        }

        if (goal != rider.Goal)
        {
            rider.Goal = goal;
            rider.To = FindNearest(elevator, goal.Y - elevator.Foot.Y);
        }

        if (elevator.Stops[rider.To].IsShut)
        {
            rider.To = FindNearest(elevator, elevator.Height);
        }

        return true;
    }

    private static int FindNearest(Elevator elevator, float height)
    {
        int nearest = elevator.Stop;
        float least = float.MaxValue;
        for (int s = 0; s < elevator.Stops.Length; s++)
        {
            float off = MathF.Abs(elevator.Stops[s].Level - height);
            if (off < least && !elevator.Stops[s].IsShut)
            {
                least = off;
                nearest = s;
            }
        }

        return nearest;
    }

    // To the middle of the doorway first: before the door on the way in, behind it on the way out.
    private void Pass(Elevator elevator, ref ElevatorRider rider)
    {
        float far = (elevator.Plan.Depth / 2) + ShaftMaker.Wall + Threshold;
        if (rider.Stage == RiderStageType.Leaving)
        {
            far = MathF.Max(0, (elevator.Plan.Depth / 2) - Threshold);
        }

        rider.IsPassing = true;
        Vector3 point = elevator.ToWorld(0, elevator.Height, far);
        _game.Navigation.Movers.MoveOff(rider.Who, point, point);
    }

    private static bool TryFindPlace(Elevator elevator, out int place)
    {
        int columns = GetColumns(elevator.Plan.Width);
        int most = Math.Min(MostRiders, columns * GetColumns(elevator.Plan.Depth));
        for (place = 0; place < most; place++)
        {
            if (!IsTaken(elevator, 0, RiderStageType.Riding, place))
            {
                return true;
            }
        }

        return false;
    }

    private static int GetColumns(float across)
    {
        return 1 + (int)(MathF.Max(0, across - (FromWall * 2)) / LeastApart);
    }

    private static float GetApart(float across, int columns)
    {
        return MathF.Min(MostApart, (across - (FromWall * 2)) / Math.Max(1, columns - 1));
    }

    // From the middle of the back row outwards, then the rows before it.
    private static Vector3 GetCabPlace(Elevator elevator, int place)
    {
        int columns = GetColumns(elevator.Plan.Width);
        int rows = GetColumns(elevator.Plan.Depth);
        float apartX = GetApart(elevator.Plan.Width, columns);
        float apartZ = GetApart(elevator.Plan.Depth, rows);
        int column = place % columns;
        int step = (column + 1) / 2;
        if (column % 2 == 1)
        {
            step = -step;
        }

        float shift = 0;
        if (columns % 2 == 0)
        {
            shift = apartX / 2;
        }

        float x = (step * apartX) + shift;
        float z = ((place / columns) - ((rows - 1) / 2f)) * apartZ;
        return elevator.ToWorld(x, elevator.Height + ShaftMaker.Sill, z);
    }

    private void StandOpen(Elevator elevator, float seconds, bool busy)
    {
        elevator.Calls &= ~(1u << elevator.Stop);
        if (busy)
        {
            elevator.Quiet = 0;
            return;
        }

        elevator.Quiet += seconds;
        if (elevator.Calls == 0 && (elevator.Quiet < QuietSeconds || !IsEmpty(elevator)))
        {
            return;
        }

        if (!IsBlocked(elevator))
        {
            elevator.Phase = ElevatorPhaseType.Closing;
            Play(elevator, DoorSound);
        }
    }

    private static bool IsEmpty(Elevator elevator)
    {
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            if (elevator.Riders[i].Stage >= RiderStageType.Boarding)
            {
                return false;
            }
        }

        return true;
    }

    // Whether anything that can move stands in the doorway.
    private bool IsBlocked(Elevator elevator)
    {
        if (elevator.Plan.Platform)
        {
            return false;
        }

        float half = (ShaftMaker.GetOpening(elevator.Plan) / 2) - 0.02f;
        float middle = (elevator.Plan.Depth / 2) + 0.03f;
        Vector3 a = elevator.ToWorld(-half, elevator.Height + 0.05f, middle - 0.12f);
        Vector3 b = elevator.ToWorld(half, elevator.Height + 2, middle + 0.12f);
        Vector3 c = elevator.ToWorld(-half, elevator.Height + 0.05f, middle + 0.12f);
        Vector3 d = elevator.ToWorld(half, elevator.Height + 2, middle - 0.12f);
        Bounds box = new Bounds(Vector3.Min(Vector3.Min(a, b), Vector3.Min(c, d)), Vector3.Max(Vector3.Max(a, b), Vector3.Max(c, d)));
        LayerMask moving = LayerMask.All.Without(PhysicsLayerType.Static);
        Span<Entity> found = stackalloc Entity[16];
        int count = _game.Physics.Overlap(in box, moving, found);
        ElevatorStop stop = elevator.Stops[elevator.Stop];
        for (int i = 0; i < count; i++)
        {
            Entity thing = found[i];
            bool own = thing == elevator.Cab || thing == stop.LeafA || thing == stop.LeafB || elevator.IsRiding(thing);
            if (!own && _game.Physics.HasBody(thing))
            {
                return true;
            }
        }

        return false;
    }

    private void Slide(Elevator elevator, float seconds, bool opens)
    {
        float step = seconds / DoorSeconds;
        if (elevator.Plan.Platform)
        {
            step = 1;
        }

        elevator.Door = Math.Clamp(opens ? elevator.Door + step : elevator.Door - step, 0, 1);
        MoveDoors(elevator, false);
        if (opens && elevator.Door == 1)
        {
            elevator.Phase = ElevatorPhaseType.Open;
            elevator.Quiet = 0;
            Tell(ElevatorEventType.Opened, elevator, elevator.Stop, Entity.None);
        }
        else if (!opens && elevator.Door == 0)
        {
            elevator.Phase = ElevatorPhaseType.Resting;
            Tell(ElevatorEventType.Shut, elevator, elevator.Stop, Entity.None);
            Leave(elevator);
        }
    }

    private void Open(Elevator elevator)
    {
        if (elevator.Phase != ElevatorPhaseType.Opening)
        {
            elevator.Phase = ElevatorPhaseType.Opening;
            Play(elevator, DoorSound);
        }
    }

    // From its doors shut: opens them again for a call here, else goes to the nearest it was called to, on the way it went first.
    private void Leave(Elevator elevator)
    {
        if (elevator.Calls == 0)
        {
            return;
        }

        if (elevator.IsCalled(elevator.Stop))
        {
            Open(elevator);
            return;
        }

        int target = FindCalled(elevator, elevator.WentUp);
        if (target < 0)
        {
            elevator.WentUp = !elevator.WentUp;
            target = FindCalled(elevator, elevator.WentUp);
        }

        elevator.Target = target;
        elevator.Phase = ElevatorPhaseType.Moving;
        Hum(elevator, true);
        Tell(ElevatorEventType.Left, elevator, elevator.Stop, Entity.None);
    }

    private static int FindCalled(Elevator elevator, bool up)
    {
        int step = up ? 1 : -1;
        for (int s = elevator.Stop + step; s >= 0 && s < elevator.Stops.Length; s += step)
        {
            if (elevator.IsCalled(s))
            {
                return s;
            }
        }

        return -1;
    }

    private void Travel(Elevator elevator, float seconds)
    {
        TakeStopOnTheWay(elevator);
        float level = elevator.Stops[elevator.Target].Level;
        float left = level - elevator.Height;
        float way = MathF.CopySign(1, left);
        left = MathF.Abs(left);
        float speed = MathF.Max(0, elevator.Velocity * way) + (Acceleration * seconds);

        // The speed from which it stops in what is left, losing no more in a frame than it may.
        float half = Acceleration * seconds / 2;
        float stops = MathF.Sqrt((half * half) + (2 * Acceleration * left)) - half;
        speed = MathF.Min(MathF.Min(speed, stops), elevator.Plan.Speed);
        elevator.Velocity = speed * way;
        elevator.Height += elevator.Velocity * seconds;
        bool there = left <= There || speed * seconds >= left - There;
        if (there)
        {
            elevator.Height = level;
            elevator.Velocity = 0;
        }

        MoveCab(elevator);
        if (!there)
        {
            return;
        }

        elevator.WentUp = way > 0;
        elevator.Stop = elevator.Target;
        elevator.Calls &= ~(1u << elevator.Stop);
        Hum(elevator, false);
        Play(elevator, BellSound);
        Tell(ElevatorEventType.Arrived, elevator, elevator.Stop, Entity.None);
        Open(elevator);
    }

    // A stop called to between the cab and where it goes is taken first, while there is room to slow down.
    private static void TakeStopOnTheWay(Elevator elevator)
    {
        float brakes = elevator.Velocity * elevator.Velocity / (2 * Acceleration);
        float toTarget = elevator.Stops[elevator.Target].Level - elevator.Height;
        for (int s = 0; s < elevator.Stops.Length; s++)
        {
            float toStop = elevator.Stops[s].Level - elevator.Height;
            bool before = toStop * toTarget > 0 && MathF.Abs(toStop) < MathF.Abs(toTarget);
            if (before && elevator.IsCalled(s) && MathF.Abs(toStop) >= brakes)
            {
                elevator.Target = s;
                toTarget = toStop;
            }
        }
    }

    // The cab and who rides it, both there after the next step.
    private void MoveCab(Elevator elevator)
    {
        Vector3 place = elevator.ToWorld(0, elevator.Height, 0);
        if (_game.Physics.HasBody(elevator.Cab))
        {
            _game.Physics.MoveKinematic(elevator.Cab, place, elevator.Turn);
        }

        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            if (elevator.Riders[i].Stage == RiderStageType.Riding)
            {
                _game.Navigation.Movers.Carry(elevator.Riders[i].Who, place.Y + ShaftMaker.Sill);
            }
        }
    }

    private void MoveDoors(Elevator elevator, bool atOnce)
    {
        for (int s = 0; s < elevator.Stops.Length; s++)
        {
            float open = 0;
            if (s == elevator.Stop && elevator.Phase != ElevatorPhaseType.Moving)
            {
                open = elevator.Door;
            }
            else if (!atOnce)
            {
                continue;
            }

            MoveLeaf(elevator, elevator.Stops[s].LeafA, elevator.Stops[s].Level, false, open, atOnce);
            MoveLeaf(elevator, elevator.Stops[s].LeafB, elevator.Stops[s].Level, true, open, atOnce);
        }

        if (!elevator.CabLeafA.IsNone)
        {
            Transform right = GetLeafPlace(elevator.Plan, false, elevator.Door, true);
            Transform left = GetLeafPlace(elevator.Plan, true, elevator.Door, true);
            _game.Transforms.SetLocal(elevator.CabLeafA, in right);
            _game.Transforms.SetLocal(elevator.CabLeafB, in left);
        }
    }

    private void MoveLeaf(Elevator elevator, Entity leaf, float level, bool left, float open, bool atOnce)
    {
        if (leaf.IsNone || !_game.Physics.HasBody(leaf))
        {
            return;
        }

        Transform local = GetLeafPlace(elevator.Plan, left, open, false);
        Vector3 place = elevator.ToWorld(local.Position.X, level, local.Position.Z);
        Quaternion turn = elevator.Turn * local.Rotation;
        if (atOnce)
        {
            _game.Physics.SetPlace(leaf, place, turn);
            return;
        }

        _game.Physics.MoveKinematic(leaf, place, turn);
    }

    private static void Rest(Elevator elevator, int stop)
    {
        elevator.Phase = ElevatorPhaseType.Resting;
        elevator.Stop = stop;
        elevator.Target = stop;
        elevator.Height = elevator.Stops[stop].Level;
        elevator.Velocity = 0;
        elevator.Door = 0;
        elevator.Calls = 0;
        elevator.WentUp = true;
    }

    private void LetGo(Elevator elevator)
    {
        MoverTable movers = _game.Navigation.Movers;
        for (int i = 0; i < elevator.Riders.Count; i++)
        {
            if (movers.Has(elevator.Riders[i].Who))
            {
                movers.PutDown(elevator.Riders[i].Who);
            }
        }

        elevator.Riders.Clear();
    }

    private void Forget(Elevator elevator)
    {
        LetGo(elevator);
        _game.Navigation.Links.RemoveAll(elevator.Cab);
        _game.Navigation.Areas.Remove(elevator.Cab);
    }

    private static Elevator? Find(List<Elevator> elevators, Entity building, int id)
    {
        for (int i = 0; i < elevators.Count; i++)
        {
            if (elevators[i].Building == building && elevators[i].Id == id)
            {
                return elevators[i];
            }
        }

        return null;
    }

    private void Tell(ElevatorEventType type, Elevator elevator, int stop, Entity who)
    {
        ElevatorEvent told = new ElevatorEvent();
        told.Type = type;
        told.Elevator = elevator;
        told.Stop = stop;
        told.Who = who;
        _events.Add(in told);
    }

    private void Play(Elevator elevator, string path)
    {
        AudioManager? audio = _game.Audio;
        if (audio is null || elevator.Plan.Platform)
        {
            return;
        }

        SoundDefinition? sound = audio.Library.FindSound(path);
        if (sound is not null)
        {
            audio.Play(sound, elevator.ToWorld(0, elevator.Height + 1.5f, 0));
        }
    }

    private void Hum(Elevator elevator, bool on)
    {
        AudioManager? audio = _game.Audio;
        if (audio is null)
        {
            return;
        }

        if (!audio.Emitters.Has(elevator.Cab))
        {
            audio.Emitters.Add(elevator.Cab, HumSound, false);
        }

        if (on)
        {
            audio.Emitters.Start(elevator.Cab);
            return;
        }

        audio.Emitters.Stop(elevator.Cab, 0.4f);
    }
}
