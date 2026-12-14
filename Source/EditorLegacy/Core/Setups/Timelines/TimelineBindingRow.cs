using FlickerVoid.EngineLegacy.Animation.Timelines;

namespace FlickerVoid.EditorLegacy.Core.Setups.Timelines;

/// <summary>
/// A row of the Timeline tab's Bindings card: the name the lanes bind to, where its entity comes from, and what a target accepts or
/// the entity a named binding names.
/// </summary>
public sealed class TimelineBindingRow(TimelineBinding binding)
{
    public TimelineBinding Binding => binding;

    public string Name => binding.Name;

    public string Source => TimelineLabels.Source(binding.Source);

    public string Detail => TimelineLabels.Detail(binding);

    public string Icon => TimelineLabels.Icon(binding.Source);
}
