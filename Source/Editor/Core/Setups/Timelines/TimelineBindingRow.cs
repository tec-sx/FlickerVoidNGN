using FlickerVoid.Engine.Animation.Timelines;

namespace FlickerVoid.Editor.Core.Setups.Timelines;

/// <summary>A row of the Clip tab's Bindings card: the name the lanes bind to and where its entity comes from.</summary>
public sealed class TimelineBindingRow(TimelineBinding binding)
{
    public TimelineBinding Binding => binding;

    public string Name => binding.Name;

    public string Source => TimelineLabels.Source(binding.Source);

    public string Icon => TimelineLabels.Icon(binding.Source);
}
