using System;
using System.Collections.Generic;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Scenes;
using Straylight.Editor.Core.Senses;

using Entity = Straylight.Editor.Game.SceneEntity;

namespace Straylight.Editor.Core.Inspector;

/// <summary>How somebody sees and hears: the numbers drawn from above, then every field with its unit.</summary>
public sealed class PerceiverViewModel : ObservableObject
{
    private readonly EditorScene _scene;
    private readonly Entity _entity;

    private PerceiverViewModel(EditorScene scene, Entity entity, IReadOnlyList<FieldViewModel> rows, NumberFieldViewModel sight, NumberFieldViewModel angle,
        NumberFieldViewModel hearing, NumberFieldViewModel near)
    {
        _scene = scene;
        _entity = entity;
        Rows = rows;
        SightRange = sight;
        SightAngle = angle;
        HearingRange = hearing;
        NearRange = near;
        sight.PropertyChanged += OnFieldChanged;
        angle.PropertyChanged += OnFieldChanged;
        hearing.PropertyChanged += OnFieldChanged;
    }

    public NumberFieldViewModel SightRange { get; }

    public NumberFieldViewModel SightAngle { get; }

    public NumberFieldViewModel HearingRange { get; }

    public NumberFieldViewModel NearRange { get; }

    public IReadOnlyList<FieldViewModel> Rows { get; }

    /// <summary>The part it sees best in, of its Senses; 0 with none.</summary>
    public double FocusAngle
    {
        get
        {
            if (!_scene.HasComponent(_entity, SightShape.SensesKind))
            {
                return 0;
            }

            return _scene.ReadNumber(_entity, SightShape.SensesKind, "focusAngle", 60);
        }
    }

    public string Summary
    {
        get
        {
            string sight = SightRange.Value.ToString("0.#", CultureInfo.InvariantCulture) + " m · ";
            string angle = SightAngle.Value.ToString("0", CultureInfo.InvariantCulture) + "° · hears ";
            return sight + angle + HearingRange.Value.ToString("0.#", CultureInfo.InvariantCulture) + " m";
        }
    }

    internal static PerceiverViewModel? Create(EditorScene scene, Entity entity, Dictionary<string, FieldViewModel> fields)
    {
        NumberFieldViewModel? sight = fields.GetValueOrDefault("sightRange") as NumberFieldViewModel;
        NumberFieldViewModel? angle = fields.GetValueOrDefault("sightAngle") as NumberFieldViewModel;
        NumberFieldViewModel? hearing = fields.GetValueOrDefault("hearingRange") as NumberFieldViewModel;
        NumberFieldViewModel? near = fields.GetValueOrDefault("nearRange") as NumberFieldViewModel;
        if (sight is null || angle is null || hearing is null || near is null)
        {
            return null;
        }

        List<FieldViewModel> rows = new List<FieldViewModel>(fields.Values);
        return new PerceiverViewModel(scene, entity, rows, sight, angle, hearing, near);
    }

    public void Refresh()
    {
        OnPropertyChanged(nameof(FocusAngle));
    }

    private void OnFieldChanged(object? sender, EventArgs change)
    {
        OnPropertyChanged(nameof(Summary));
    }
}
