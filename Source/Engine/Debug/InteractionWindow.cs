using System.Numerics;

using Arch.Core;

using FlickerVoid.Engine.Interaction.Debugging;
using FlickerVoid.Engine.Interaction.Interactables;
using FlickerVoid.Engine.Interaction.Interactors;
using FlickerVoid.Engine.Physics;
using FlickerVoid.Engine.Rendering.Cameras;
using FlickerVoid.Engine.Rendering.Extraction;
using FlickerVoid.Engine.Runtime.Components;
using FlickerVoid.Engine.Runtime.Geometry;

using Hexa.NET.ImGui;

namespace FlickerVoid.Engine.Debug;

/// <summary>
/// The interaction's readout, as the Unreal debug subsystem drew it: the watched interactor's trace candidates, the occlusion gate,
/// the interaction under way, its offers, its focus and state, and its last input; and, with <c>interaction.Debug.Draw</c>, its
/// trace and near range drawn over the game (and the boxes of the interactables in range at 2). <c>interaction.Debug.Hud</c> opens it.
/// </summary>
public sealed class InteractionWindow : DebugWindow
{
    private const int RangeSegments = 64;
    private const int HitSegments = 16;

    private static readonly Vector4 Header = new(1, 1, 0, 1);
    private static readonly Vector4 Text = new(1, 1, 1, 1);
    private static readonly Vector4 Good = new(0, 1, 0, 1);
    private static readonly Vector4 Bad = new(1, 0.25f, 0.25f, 1);
    private static readonly QueryDescription Interactables = new QueryDescription().WithAll<ActiveInteractable, Transform>();

    private readonly World _world;
    private readonly InteractionSystem _interaction;
    public InteractionWindow(World world, InteractionSystem interaction)
        : base("Interaction", "Engine")
    {
        _world = world;
        _interaction = interaction;
    }

    public override Vector2 DefaultSize => new(420, 360);

    public override void Render()
    {
        InteractionDebug debug = _interaction.Debug;
        Entity interactor = debug.Interactor;
        bool hud = _interaction.Settings.DebugHud.Value;
        if (ImGui.Checkbox("Readout on its own", ref hud))
        {
            _interaction.Settings.DebugHud.Value = hud;
        }

        int draw = _interaction.Settings.DebugDraw.Value;
        if (ImGui.SliderInt("Draw", ref draw, 0, 2))
        {
            _interaction.Settings.DebugDraw.Value = draw;
        }

        ImGui.Separator();
        if (interactor == Entity.Null || !_world.IsAlive(interactor))
        {
            ImGui.TextUnformatted("No interactor traces.");
            return;
        }

        Entity focus = _interaction.GetFocus(interactor);
        DrawCandidates(debug, interactor, focus);
        DrawOcclusion(debug);
        DrawOffers(interactor);
        DrawSummary(debug, interactor, focus);
    }

    public override void DrawOverlay()
    {
        if (_interaction.Settings.DebugHud.Value)
        {
            IsOpen = true;
        }

        int level = _interaction.Settings.DebugDraw.Value;
        Entity interactor = _interaction.Debug.Interactor;
        if (level <= 0 || interactor == Entity.Null || !_world.IsAlive(interactor) || ActiveCamera.Find(_world) is not RenderCamera camera)
        {
            return;
        }

        Vector2 size = ImGui.GetIO().DisplaySize;
        CameraView view = CameraView.Create(camera.Camera, camera.Transform, (int)size.X, (int)size.Y);
        ImDrawListPtr list = ImGui.GetBackgroundDrawList();
        Projector projector = new(view.ViewProjection, size);
        DrawRange(list, projector, interactor);
        DrawTrace(list, projector);
        if (level >= 2)
        {
            DrawBoxes(list, projector, interactor);
        }
    }

    private void DrawCandidates(InteractionDebug debug, Entity interactor, Entity focus)
    {
        ImGui.TextColored(Header, "-- Interaction Candidates --");
        Vector3 from = GetPosition(interactor);
        ActiveInteractor? active = GetActive(interactor);
        foreach (RayHit hit in debug.Hits)
        {
            Entity candidate = _interaction.FindInteractableOwner(hit.Entity);
            if (candidate == Entity.Null || !_world.TryGet(candidate, out ActiveInteractable interactable) || !interactable.CanInteract)
            {
                continue;
            }

            bool focused = candidate == focus;
            bool compatible = active is not null && interactable.Definition.Accepts(active.Kind);
            float distance = Vector3.Distance(hit.Point, from);
            string marker = focused ? "* " : "  ";
            string name = Describe(candidate);
            string yes = compatible ? "Yes" : "No";
            string line = $"{marker}{name}:  Distance={distance:0.00}  State={interactable.State}  Weight={interactable.Definition.DetectionWeight} IsCompatible={yes}";
            Vector4 color = focused && compatible ? Header : Text;
            ImGui.TextColored(color, line);
        }
    }

    private void DrawOcclusion(InteractionDebug debug)
    {
        string gate = "open";
        string occluder = string.Empty;
        if (debug.Occlusion is { } met)
        {
            Entity owner = _interaction.FindInteractableOwner(met.Entity);
            bool blocked = owner != debug.OcclusionTarget && met.Entity != debug.OcclusionTarget;
            if (blocked)
            {
                gate = "blocked";
                occluder = Describe(met.Entity);
            }
        }

        ImGui.Spacing();
        ImGui.TextUnformatted($"Occlusion: gate={gate} {occluder}");
        if (_interaction.GetInteractorState(debug.Interactor) == InteractorState.Interacting && debug.ActiveAction.IsValid)
        {
            ImGui.TextColored(Header, $"Active: {debug.ActiveAction.Name} {debug.Progress * 100:0}%");
        }

    }

    private void DrawOffers(Entity interactor)
    {
        ImGui.Spacing();
        ImGui.TextColored(Header, "-- Offers --");
        IReadOnlyList<OfferView> offers = _interaction.GetOffers(interactor);
        if (offers.Count == 0)
        {
            ImGui.TextUnformatted("None");
            return;
        }

        foreach (OfferView offer in offers)
        {
            string status = "AVAILABLE";
            if (offer.Uses == 0)
            {
                status = "SPENT";
            }
            else if (!offer.Available)
            {
                status = "LOCKED";
            }

            ImGui.TextUnformatted($"  [{offer.Input.Name}] {offer.Action.Name} {status} Uses={offer.Uses}");
        }

    }

    private void DrawSummary(InteractionDebug debug, Entity interactor, Entity focus)
    {
        int inRange = CountInRange(interactor);
        string focused = focus == Entity.Null ? "none" : Describe(focus);
        ImGui.Spacing();
        ImGui.TextColored(Header, $"Focused={focused} Candidates={debug.Hits.Count} InRange={inRange}");
        InteractorState state = _interaction.GetInteractorState(interactor);
        ImGui.TextColored(Header, $"Interactor={state}");
        if (debug.Outcome == DebugOutcome.None)
        {
            return;
        }

        string outcome;
        Vector4 color;
        switch (debug.Outcome)
        {
            case DebugOutcome.Succeeded:
                outcome = "SUCCESS";
                color = Good;
                break;
            case DebugOutcome.Disabled:
                outcome = "FAILED (requirement not met)";
                color = Bad;
                break;
            default:
                outcome = "FAILED (no prompt)";
                color = Bad;
                break;
        }

        double age = _interaction.Clock - debug.LastInputTime;
        if (age >= 2)
        {
            color = Text;
        }

        ImGui.TextColored(color, $"Last={debug.LastInput.Name} {outcome} ({age:0.0}s ago)");
    }

    private void DrawRange(ImDrawListPtr list, Projector projector, Entity interactor)
    {
        Vector3 center = GetPosition(interactor);
        float radius = _interaction.Settings.NearDistance.Value;
        uint color = ImGui.GetColorU32(new Vector4(0, 0.5f, 1, 1));
        Vector3 previous = center + new Vector3(radius, 0, 0);
        for (int segment = 1; segment <= RangeSegments; segment++)
        {
            float angle = segment * MathF.Tau / RangeSegments;
            Vector3 next = center + new Vector3(MathF.Cos(angle) * radius, 0, MathF.Sin(angle) * radius);
            projector.Line(list, previous, next, color);
            previous = next;
        }
    }

    private void DrawTrace(ImDrawListPtr list, Projector projector)
    {
        InteractionDebug debug = _interaction.Debug;
        if (debug.Trace is not { } trace)
        {
            return;
        }

        uint yellow = ImGui.GetColorU32(Header);
        uint green = ImGui.GetColorU32(Good);
        uint blue = ImGui.GetColorU32(new Vector4(0, 0.4f, 1, 1));
        if (projector.TryProject(trace.Start, out Vector2 start))
        {
            list.AddCircleFilled(start, 3, yellow);
        }

        Vector3 direction = trace.End - trace.Start;
        foreach (RayHit hit in debug.Hits)
        {
            projector.Line(list, trace.Start, hit.Point, green);
            projector.Disc(list, hit.Point, direction, trace.Radius, green);
        }

        if (debug.Hits.Count == 0)
        {
            projector.Line(list, trace.Start, trace.End, blue);
            projector.Disc(list, trace.End, direction, trace.Radius, blue);
        }
    }

    private void DrawBoxes(ImDrawListPtr list, Projector projector, Entity interactor)
    {
        Entity focus = _interaction.GetFocus(interactor);
        Vector3 from = GetPosition(interactor);
        float near = _interaction.Settings.NearDistance.Value;
        uint green = ImGui.GetColorU32(Good);
        uint yellow = ImGui.GetColorU32(Header);
        _world.Query(in Interactables, (Entity entity, ref Transform transform) =>
        {
            if (Vector3.Distance(transform.Position, from) > near)
            {
                return;
            }

            Bounds bounds = _interaction.GetBounds(entity);
            if (bounds.IsEmpty)
            {
                return;
            }

            uint color = entity == focus ? green : yellow;
            projector.Box(list, bounds, color);
        });
    }

    private int CountInRange(Entity interactor)
    {
        Vector3 from = GetPosition(interactor);
        float near = _interaction.Settings.NearDistance.Value;
        int count = 0;
        _world.Query(in Interactables, (ref Transform transform) =>
        {
            if (Vector3.Distance(transform.Position, from) <= near)
            {
                count++;
            }
        });
        return count;
    }

    private Vector3 GetPosition(Entity entity)
    {
        if (_world.TryGet(entity, out Transform transform))
        {
            return transform.Position;
        }

        return Vector3.Zero;
    }

    private ActiveInteractor? GetActive(Entity interactor)
    {
        if (_world.TryGet(interactor, out ActiveInteractor? active))
        {
            return active;
        }

        return null;
    }

    private string Describe(Entity entity)
    {
        if (_world.IsAlive(entity) && _world.TryGet(entity, out EntityName name))
        {
            return name.Value;
        }

        return "?";
    }

    /// <summary>Draws world points, lines, discs and boxes on the screen through a view-projection.</summary>
    private readonly struct Projector(Matrix4x4 viewProjection, Vector2 size)
    {
        public bool TryProject(Vector3 point, out Vector2 screen)
        {
            screen = Vector2.Zero;
            Vector4 world = new(point, 1);
            Vector4 clip = Vector4.Transform(world, viewProjection);
            if (clip.W <= 1e-5f)
            {
                return false;
            }

            float x = ((clip.X / clip.W) + 1) * 0.5f * size.X;
            float y = (1 - (clip.Y / clip.W)) * 0.5f * size.Y;
            screen = new Vector2(x, y);
            return true;
        }

        public void Line(ImDrawListPtr list, Vector3 from, Vector3 to, uint color)
        {
            if (TryProject(from, out Vector2 start) && TryProject(to, out Vector2 end))
            {
                list.AddLine(start, end, color);
            }
        }

        /// <summary>A circle of the radius about the point, square to the direction, as the trace's sphere seen along it.</summary>
        public void Disc(ImDrawListPtr list, Vector3 center, Vector3 direction, float radius, uint color)
        {
            Vector3 forward = direction.LengthSquared() > 1e-8f ? Vector3.Normalize(direction) : Vector3.UnitZ;
            Vector3 side = Vector3.Cross(forward, Vector3.UnitY);
            if (side.LengthSquared() < 1e-6f)
            {
                side = Vector3.UnitX;
            }

            side = Vector3.Normalize(side);
            Vector3 up = Vector3.Cross(side, forward);
            Vector3 previous = center + (side * radius);
            for (int segment = 1; segment <= HitSegments; segment++)
            {
                float angle = segment * MathF.Tau / HitSegments;
                Vector3 next = center + (side * (MathF.Cos(angle) * radius)) + (up * (MathF.Sin(angle) * radius));
                Line(list, previous, next, color);
                previous = next;
            }
        }

        public void Box(ImDrawListPtr list, Bounds bounds, uint color)
        {
            Vector3 min = bounds.Min;
            Vector3 max = bounds.Max;
            Vector3[] corners =
            [
                new(min.X, min.Y, min.Z), new(max.X, min.Y, min.Z), new(max.X, min.Y, max.Z), new(min.X, min.Y, max.Z),
                new(min.X, max.Y, min.Z), new(max.X, max.Y, min.Z), new(max.X, max.Y, max.Z), new(min.X, max.Y, max.Z),
            ];
            for (int edge = 0; edge < 4; edge++)
            {
                int next = (edge + 1) % 4;
                Line(list, corners[edge], corners[next], color);
                Line(list, corners[edge + 4], corners[next + 4], color);
                Line(list, corners[edge], corners[edge + 4], color);
            }
        }
    }
}
