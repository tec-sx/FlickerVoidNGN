using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using Straylight.Editor.Core.Characters;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Setups.Timelines;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Acts.Files;
using Straylight.Extensions.Acts.Placing;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Acts;

/// <summary>What is drawn over the stage and taken hold of there: the spot, the marks with the ways to them, the points where hands meet and the ghosts.</summary>
public sealed partial class ActStage
{
    /// <summary>How far from the others' a joint of a ghost has to be to be drawn: less is not seen.</summary>
    private const float Differs = 0.015f;

    /// <summary>Shorter bones, as those of fingers, are left out of a ghost.</summary>
    private const float LeastBone = 0.045f;
    private const float HeadRadius = 0.11f;
    private const float StartRadius = 0.09f;

    /// <summary>How far past the mark the line it is fitted along goes.</summary>
    private const float FitPast = 0.5f;

    private static readonly Vector4 GhostColor = new Vector4(1, 1, 1, 0.9f);
    private static readonly Vector4 PieceColor = new Vector4(0.8f, 0.76f, 0.7f, 0.6f);

    public override void Draw(OverlayBuilder overlay)
    {
        _labels.Clear();
        ActFile? file = _editing.File;
        ActLayout? layout = _rehearsal?.Layout;
        if (!_isShown || file is null || layout is null)
        {
            return;
        }

        DrawGhosts(overlay, file);
        if (_hidesMarks)
        {
            return;
        }

        DrawPieces(overlay);
        ActVersion version = file.Versions[_editing.Shown];
        overlay.AddLine(new Vector3(-0.09f, Over, 0), new Vector3(0.09f, Over, 0), SpotColor, 2);
        overlay.AddLine(new Vector3(0, Over, -0.09f), new Vector3(0, Over, 0.16f), SpotColor, 2);
        if (version.Ring.Length > 0)
        {
            overlay.AddCircle(new Vector3(0, Over, 0), Vector3.UnitY, version.RingRadius, SpotColor with { W = 0.5f }, 1);
        }

        ActRefusal why = _why[_editing.Shown];
        for (int role = 0; role < file.People; role++)
        {
            bool isWrong = why.Type != ActRefusalType.None && why.Role == role;
            bool isLit = role == _editing.ChosenRole || (_metIndex == role && (_met == GripType.Mark || _met == GripType.Facing || _met == GripType.Start));
            Vector4 color = isWrong ? WrongColor : ActColors.Get(role, _cast[role].IsNone ? 0.5f : 1);
            DrawWay(overlay, file, role, isLit, color);
            DrawMark(overlay, layout, role, isLit, color);
            if (isLit && version.Marks[role].FitLimb.Length > 0)
            {
                DrawFit(overlay, file, role, color);
            }

            if (isWrong || isLit)
            {
                string note = isWrong ? why.GetText().Text : string.Empty;
                _labels.Add(new CharacterLabel(GetPlace(role), file.Roles[role].Name, CharacterLabelKind.Joint, note));
            }
        }

        for (int i = 0; i < version.Meets.Length && i < ActLayout.MostMeets; i++)
        {
            Vector3 place = GetMeet(version, i);
            bool isLit = i == _editing.ChosenMeet || (_met == GripType.Meet && _metIndex == i);
            Vector4 color = isLit ? Lit : new Vector4(1, 1, 1, 0.85f);
            Vector3 foot = new Vector3(place.X, Over, place.Z);
            overlay.AddDashedLine(foot, place, color with { W = 0.4f }, 1);
            overlay.AddHandle(place, 4, color, new Vector4(0.08f, 0.07f, 0.06f, 1));
            if (isLit)
            {
                _labels.Add(new CharacterLabel(place, version.Meets[i].Name, CharacterLabelKind.Joint));
            }
        }
    }

    private void DrawMark(OverlayBuilder overlay, ActLayout layout, int role, bool isLit, Vector4 color)
    {
        Vector3 place = GetPlace(role);
        float yaw = layout.GetFacing(role);
        Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
        Span<Vector3> disc = stackalloc Vector3[24];
        for (int i = 0; i < disc.Length; i++)
        {
            float angle = MathF.Tau * i / disc.Length;
            disc[i] = place + (Radius * new Vector3(MathF.Sin(angle), 0, MathF.Cos(angle)));
        }

        overlay.AddFill(disc, color with { W = isLit ? 0.45f : 0.25f });
        overlay.AddLoop(disc, color, isLit ? 3 : 2, _cast[role].IsNone);
        overlay.AddLine(place + (ahead * Radius), place + (ahead * Handle), color, 2);
        overlay.AddDot(place + (ahead * Handle), _met == GripType.Facing && _metIndex == role ? 6 : 4, color);
    }

    // The walk to the mark from where they come from, and the ring about it from which the last step is taken.
    private void DrawWay(OverlayBuilder overlay, ActFile file, int role, bool isLit, Vector4 color)
    {
        if (_cast[role].IsNone || !Walks(file, role))
        {
            return;
        }

        Vector4 faint = color with { W = isLit ? 0.9f : 0.45f };
        Vector3 place = GetPlace(role);
        overlay.AddCircle(place, Vector3.UnitY, ActLayout.LastStep, faint, 1, true);
        Vector3 start = GetStart(file, role) + new Vector3(0, Over, 0);
        overlay.AddCircle(start, Vector3.UnitY, StartRadius, faint, _met == GripType.Start && _metIndex == role ? 3 : 2);
        Vector3 way = place - start;
        float length = way.Length();
        if (length < Radius + StartRadius)
        {
            return;
        }

        Vector3 along = way / length;
        Vector3 end = place - (Radius * along);
        Vector3 back = end - (0.12f * along);
        Vector3 aside = 0.05f * new Vector3(-along.Z, 0, along.X);
        overlay.AddDashedLine(start + (StartRadius * along), back, faint, 2);
        overlay.AddTriangle(end, back + aside, back - aside, faint);
    }

    // The line a mark is moved along until the hand gets there, and where the file has it.
    private void DrawFit(OverlayBuilder overlay, ActFile file, int role, Vector4 color)
    {
        Vector3 up = new Vector3(0, Over, 0);
        Vector3 place = GetPlace(role) with { Y = Over };
        Vector3 away = place - up;
        if (away.LengthSquared() < Differs)
        {
            return;
        }

        Vector3 past = Vector3.Normalize(away) * FitPast;
        overlay.AddLine(up, place + past, color with { W = 0.6f }, 1);
        overlay.AddCircle(GetWrittenMark(file, role) + up, Vector3.UnitY, 0.05f, color, 2);
    }

    private void DrawPieces(OverlayBuilder overlay)
    {
        for (int i = 0; i < _pieces.Count; i++)
        {
            ActPiece piece = _pieces[i];
            bool isLit = _met == GripType.Piece && _metIndex == i;
            if (piece.IsThere)
            {
                Matrix4x4 place = Matrix4x4.CreateTranslation(piece.Place);
                overlay.AddDashedBox(piece.Low, piece.High, in place, isLit ? Lit : PieceColor, 1);
            }
        }
    }

    // Whoever is shown at another size as dashed lines over the first, and of the others what is elsewhere for it, as a hand that lands lower.
    private void DrawGhosts(OverlayBuilder overlay, ActFile file)
    {
        if (_others[0].IsNone)
        {
            return;
        }

        for (int role = 0; role < file.People; role++)
        {
            string name = file.Roles[role].Name;
            ShotFigure? ghost = SceneTimelinePreview.ReadFigure(Scene.Game, name, name, _others[role], true);
            ShotFigure? figure = SceneTimelinePreview.ReadFigure(Scene.Game, name, name, _cast[role], false);
            if (ghost is null || figure is null)
            {
                continue;
            }

            float size = _editing.GetGhost(role);
            DrawGhost(overlay, ghost, figure, size > 0 ? GhostColor : ActColors.Get(role, 1), size > 0);
            if (size > 0)
            {
                Vector3 head = FindTop(ghost);
                overlay.AddCircle(head, Camera.Forward, HeadRadius * size, GhostColor, 2, true);
                string label = size.ToString("0.00", CultureInfo.InvariantCulture);
                _labels.Add(new CharacterLabel(head, label, CharacterLabelKind.Joint));
            }
        }
    }

    private static void DrawGhost(OverlayBuilder overlay, ShotFigure ghost, ShotFigure figure, Vector4 color, bool isWhole)
    {
        Vector3[] joints = ghost.Pose.Joints;
        Vector3[] others = figure.Pose.Joints;
        int[] parents = ghost.Pose.Parents;
        for (int i = 0; i < joints.Length && i < others.Length; i++)
        {
            int parent = parents[i];
            if (parent < 0 || parents[parent] < 0 || Vector3.Distance(joints[i], joints[parent]) < LeastBone)
            {
                continue;
            }

            if (isWhole || Vector3.Distance(joints[i], others[i]) > Differs)
            {
                overlay.AddDashedLine(joints[parent], joints[i], color, 2);
            }
        }
    }

    private static Vector3 FindTop(ShotFigure figure)
    {
        Vector3 top = figure.Pose.Joints[0];
        for (int i = 1; i < figure.Pose.Joints.Length; i++)
        {
            if (figure.Pose.Joints[i].Y > top.Y)
            {
                top = figure.Pose.Joints[i];
            }
        }

        return top;
    }

    // The role's mark where the ground under it is.
    private Vector3 GetPlace(int role)
    {
        return _rehearsal!.GetStand(role) + new Vector3(0, Over, 0);
    }

    // What the pointer is over: the points where hands meet first, then a mark's handle and where one comes from, then the mark itself and what stands there.
    private void Find(Vector2 pixel, int width, int height)
    {
        _met = GripType.None;
        _metIndex = -1;
        ActFile? file = _editing.File;
        ActLayout? layout = _rehearsal?.Layout;
        if (!_isShown || _hidesMarks || file is null || layout is null)
        {
            return;
        }

        ActVersion version = file.Versions[_editing.Shown];
        float least = NearPixels;
        for (int i = 0; i < version.Meets.Length && i < ActLayout.MostMeets; i++)
        {
            Take(GripType.Meet, i, GetMeet(version, i), pixel, width, height, ref least);
        }

        for (int role = 0; role < file.People && _met != GripType.Meet; role++)
        {
            if (!_cast[role].IsNone && Walks(file, role))
            {
                Take(GripType.Start, role, GetStart(file, role), pixel, width, height, ref least);
            }

            if (version.Marks[role].IsSet && !version.Marks[role].Stays && !IsOnRing(version, role))
            {
                float yaw = layout.GetFacing(role);
                Vector3 ahead = new Vector3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
                Take(GripType.Facing, role, GetPlace(role) + (ahead * Handle), pixel, width, height, ref least);
            }
        }

        float nearest = Radius;
        for (int role = 0; role < file.People && _met == GripType.None; role++)
        {
            Vector3 place = GetPlace(role);
            Vector3 at;
            bool isMoved = IsOnRing(version, role) || (version.Marks[role].IsSet && !version.Marks[role].Stays);
            if (isMoved && TryMeetGround(pixel, width, height, place.Y, out at) && Vector3.Distance(at, place) < nearest)
            {
                nearest = Vector3.Distance(at, place);
                _met = GripType.Mark;
                _metIndex = role;
            }
        }

        if (_met == GripType.None)
        {
            FindPiece(pixel, width, height);
        }
    }

    private void FindPiece(Vector2 pixel, int width, int height)
    {
        Ray ray = Camera.GetRay(pixel, width, height);
        float nearest = float.PositiveInfinity;
        for (int i = 0; i < _pieces.Count; i++)
        {
            ActPiece piece = _pieces[i];
            float distance;
            if (piece.IsThere && ray.IntersectBox(piece.Place + piece.Low, piece.Place + piece.High, out distance) && distance < nearest)
            {
                nearest = distance;
                _met = GripType.Piece;
                _metIndex = i;
            }
        }
    }

    private void Take(GripType grip, int index, Vector3 place, Vector2 pixel, int width, int height, ref float least)
    {
        Vector2 shown = Camera.Project(place, width, height);
        float far = Vector2.Distance(shown, pixel);
        if (far < least)
        {
            least = far;
            _met = grip;
            _metIndex = index;
        }
    }
}
