using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Cameras;
using Straylight.Editor.Core.Overlays;
using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Game;
using Straylight.Engine.Services.Mathematics;
using Straylight.Extensions.Senses;
using Straylight.Extensions.Senses.Awareness;
using Straylight.Extensions.Senses.Probing;
using Straylight.Framework.Entities;

namespace Straylight.Editor.Core.Senses;

/// <summary>
/// "What do they notice?": the ground about the selected perceiver marked by what it would notice of somebody there, and the mouse as
/// that somebody, with how lit, how seen and how heard they would be. The game the editor shows answers, so it is what play would
/// give; no file changes.
/// </summary>
public sealed partial class NoticePreview : ObservableObject
{
    private const float PostHeight = 1.7f;
    private const float FeetRadius = 0.28f;
    private const float Lift = 0.04f;

    private static readonly Vector4 Seen = EditorIcons.SelectedColor;
    private static readonly Vector4 Unseen = new Vector4(0.75f, 0.72f, 0.68f, 0.7f);
    private static readonly Vector4 Post = new Vector4(1, 0.96f, 0.9f, 0.95f);

    private readonly EditorScene _scene;
    private readonly List<WearChoice> _wears = new List<WearChoice>();
    private SightShape _shape;
    private Notice _notice;
    private Vector3 _pointed;
    private bool _isPointing;

    public NoticePreview(EditorScene scene)
    {
        _scene = scene;
    }

    public NoticeField Field { get; } = new NoticeField();

    /// <summary>Whose eyes and ears are asked while it is on; it stays while another thing, such as a lamp, is selected and moved.</summary>
    public SceneEntity? Perceiver { get; private set; }

    [ObservableProperty]
    public partial bool IsOn { get; private set; }

    /// <summary>Whether the mouse stands on ground, so there is something to read beside it.</summary>
    [ObservableProperty]
    public partial bool HasReadout { get; private set; }

    /// <summary>Still, walking or running, as the bar's segments stand.</summary>
    [ObservableProperty]
    public partial int PaceIndex { get; set; } = 1;

    /// <summary>What it may wear, of the settings' own list.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<WearChoice> Wears { get; private set; } = Array.Empty<WearChoice>();

    [ObservableProperty]
    public partial string Watcher { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Verdict { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string Reason { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string LightText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string SeenText { get; private set; } = string.Empty;

    [ObservableProperty]
    public partial string HeardText { get; private set; } = string.Empty;

    /// <summary>Beside the mouse, in the view's own units.</summary>
    [ObservableProperty]
    public partial double Left { get; private set; }

    [ObservableProperty]
    public partial double Top { get; private set; }

    /// <summary>What was asked of last, for those who look for more than the words.</summary>
    public Notice Notice
    {
        get
        {
            return _notice;
        }
    }

    /// <summary>Whether the entity perceives and the game can answer for it.</summary>
    public bool CanShow(SceneEntity? entity)
    {
        return entity is not null && _scene.HasComponent(entity, SightShape.PerceiverKind) && Find() is not null;
    }

    public void Start(SceneEntity perceiver)
    {
        SensesExtension? senses = Find();
        if (senses is null)
        {
            return;
        }

        _wears.Clear();
        for (int i = 0; i < senses.Settings.Wear.Count; i++)
        {
            string tag = _scene.Game.Tags.GetName(senses.Settings.Wear[i].Tag);
            int dot = tag.LastIndexOf('.');
            _wears.Add(new WearChoice(tag.Substring(dot + 1), tag));
        }

        Wears = _wears.ToArray();
        Watcher = perceiver.Name;
        Perceiver = perceiver;
        Field.Clear();
        IsOn = true;
    }

    public void Stop()
    {
        IsOn = false;
        Perceiver = null;
        Leave();
    }

    /// <summary>The mouse stands here now: the ground under it is where the stand-in is.</summary>
    public void Point(EditorCamera camera, Vector2 pixel, int width, int height)
    {
        Ray ray = camera.GetRay(pixel, width, height);
        float distance;
        _isPointing = _scene.View.Raycast(ray, out distance);
        if (_isPointing)
        {
            // A little back from what was hit, so a wall pointed at gives the ground before it.
            Vector3 hit = ray.Origin + (ray.Direction * MathF.Max(distance - 0.05f, 0));
            Vector3 ground;
            _isPointing = NoticeField.TryFindGround(_scene.Game, hit + new Vector3(0, 0.05f, 0), out ground);
            _pointed = ground;
        }

        Left = pixel.X + 18;
        Top = pixel.Y + 14;
        HasReadout = _isPointing;
    }

    public void Leave()
    {
        _isPointing = false;
        HasReadout = false;
    }

    /// <summary>Asks of some more ground and of where the mouse is, once a frame; it stops once its perceiver is gone.</summary>
    public void Advance()
    {
        SceneEntity? perceiver = Perceiver;
        SensesExtension? senses = Find();
        if (perceiver is null)
        {
            return;
        }

        if (senses is null || !_scene.IsAlive(perceiver) || !_scene.HasComponent(perceiver, SightShape.PerceiverKind))
        {
            Stop();
            return;
        }

        EntityId id;
        Entity entity = Entity.None;
        if (EntityId.TryParse(perceiver.Id, out id))
        {
            entity = _scene.Game.Names.Find(id);
        }

        if (entity.IsNone || !_scene.Game.Navigation.Perception.IsPerceiver(entity))
        {
            return;
        }

        Transform place = ScenePlacement.GetShown(_scene, perceiver);
        _shape = new SightShape(_scene, perceiver, in place);
        StandIn standIn = GetStandIn(senses.Settings);
        senses.Probe.Begin();
        Field.Advance(_scene.Game, senses, entity, in _shape, in standIn);
        if (_isPointing)
        {
            _notice = senses.Probe.Look(entity, _pointed, in standIn);
            senses.Probe.Listen(entity, _pointed, in standIn, ref _notice);
            Describe();
        }
    }

    public void Draw(OverlayBuilder overlay)
    {
        Field.Draw(overlay);
        if (!_isPointing)
        {
            return;
        }

        Vector3 lift = new Vector3(0, Lift, 0);
        Vector3 head = _pointed + new Vector3(0, PostHeight, 0);
        overlay.AddCircle(_pointed + lift, Vector3.UnitY, FeetRadius, Post, OverlayLines.Bold);
        overlay.AddLine(_pointed + lift, head, Post, OverlayLines.Handle);
        overlay.AddDot(head, 5, Post);
        if (_notice.Seen > 0)
        {
            overlay.AddLine(_shape.Eyes, head, Seen, OverlayLines.Bold);
        }
        else
        {
            overlay.AddDashedLine(_shape.Eyes, head, Unseen, OverlayLines.Thin);
        }
    }

    private StandIn GetStandIn(SensesSettings settings)
    {
        StandIn standIn = new StandIn();
        standIn.Height = PostHeight;
        if (PaceIndex == 1)
        {
            standIn.Speed = settings.WalkSpeed;
        }
        else if (PaceIndex == 2)
        {
            standIn.Speed = settings.RunSpeed;
        }

        for (int i = 0; i < _wears.Count; i++)
        {
            if (_wears[i].IsWorn)
            {
                standIn.Wears |= 1ul << i;
            }
        }

        return standIn;
    }

    private void Describe()
    {
        LightText = Percent(_notice.Light);
        SeenText = Percent(_notice.Seen);
        HeardText = "no";
        if (_notice.Heard > 0)
        {
            int steps = (int)MathF.Ceiling(AwarenessTable.CuriousLevel / MathF.Max(_notice.StepLevel, 1e-4f));
            HeardText = Percent(_notice.Heard) + ", " + Number(_notice.Way) + " m to go, curious after " + Count(steps, "step");
        }
        else if (PaceIndex == 0)
        {
            HeardText = "makes no sound";
        }

        if (_notice.Stage == AwarenessType.Sure)
        {
            Verdict = "Known in " + Number(_notice.Seconds) + " s";
            Reason = "Curious in " + Number(_notice.Seconds * AwarenessTable.CuriousLevel) + " s, suspicious in "
                + Number(_notice.Seconds * AwarenessTable.SuspiciousLevel) + " s";
            return;
        }

        if (_notice.Stage > AwarenessType.None)
        {
            Verdict = "Suspected in " + Number(_notice.Seconds * AwarenessTable.SuspiciousLevel) + " s, never known";
            Reason = "Too dim or too far to tell who it is";
            if (_notice.IsMasked)
            {
                Reason = "What it wears hides who it is from here";
            }

            return;
        }

        Verdict = "Not seen";
        Reason = "Outside the view";
        if (_notice.IsHidden)
        {
            Reason = "Something stands in the way";
        }
        else if (_notice.IsInView)
        {
            Reason = "Too dim or too far to be noticed";
        }
    }

    private SensesExtension? Find()
    {
        SensesExtension? senses;
        _scene.Game.Modules.TryGet(out senses);
        return senses;
    }

    private static string Percent(float share)
    {
        return MathF.Round(share * 100).ToString("0", CultureInfo.InvariantCulture) + " %";
    }

    private static string Number(float value)
    {
        return value.ToString("0.#", CultureInfo.InvariantCulture);
    }

    private static string Count(int count, string what)
    {
        string text = count.ToString(CultureInfo.InvariantCulture) + " " + what;
        if (count != 1)
        {
            text += "s";
        }

        return text;
    }
}
