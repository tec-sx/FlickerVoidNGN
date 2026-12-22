using CommunityToolkit.Mvvm.ComponentModel;
using Straylight.Extensions.Gameplay.Character.Stances;

using Straylight.Framework.Gameplay.Animation.Graphs.Nodes;
using Straylight.Framework.Gameplay.Animation.Timelines;

namespace Straylight.Editor.Core.Setups.Timelines;

/// <summary>
/// The Timeline tab's Stance card: where the timeline's player stands before it plays, before which place and reaching it with which
/// limb, and, from the preview, how far it stands from what it reaches and how far its limb falls short.
/// </summary>
public sealed partial class SetupTimelinesViewModel
{
    private readonly Dictionary<string, TimelinePlace> _stancePlaces = new(StringComparer.Ordinal);

    public bool HasStance => TimelineStances.Get(File) is not null;

    /// <summary>The place the stance stands before (<c>Door · Reach</c>), picked from <see cref="StanceAtChoices"/>.</summary>
    public string? StanceAt
    {
        get => TimelineStances.Get(File) is { } stance ? TimelineLabels.Target(stance.At) : null;
        set
        {
            if (value is null || TimelineStances.Get(File) is not { } stance || !_stancePlaces.TryGetValue(value, out TimelinePlace? picked))
            {
                return;
            }

            if (stance.At.Binding == picked.Binding && stance.At.Place == picked.Place)
            {
                return;
            }

            stance.At = new TimelinePlace { Binding = picked.Binding, Place = picked.Place };
            Edited();
        }
    }

    /// <summary>The places a stance may stand before: the reach, the entity and its nested places of each binding but the player.</summary>
    [ObservableProperty]
    public partial IReadOnlyList<string> StanceAtChoices { get; private set; } = [];

    /// <summary>The limb the stance stands the player to reach with, in the character file.</summary>
    public string StanceLimb
    {
        get => TimelineStances.Get(File)?.Limb ?? "";
        set
        {
            string limb = (value ?? "").Trim();
            if (value is not null && TimelineStances.Get(File) is { } stance && stance.Limb != limb)
            {
                stance.Limb = limb;
                Edited();
            }
        }
    }

    /// <summary>Metres to stand from the place without a limb; zero takes the engine's default.</summary>
    public double StanceDistance
    {
        get => TimelineStances.Get(File)?.Distance ?? 0;
        set
        {
            float distance = (float)Math.Max(value, 0);
            if (TimelineStances.Get(File) is { } stance && stance.Distance != distance)
            {
                stance.Distance = distance;
                Edited();
            }
        }
    }

    /// <summary>How far the preview's stance stands the player from what it reaches, flat (<c>0.70 m</c>); empty without one.</summary>
    public string StanceStands => Shot is { Stands: >= 0 } shot ? TimelineLabels.Metres(shot.Stands) : "";

    /// <summary>How far the preview's limb falls short of what it reaches (<c>0.12 m</c>), <c>0</c> when it reaches it; empty without a stance.</summary>
    public string StanceShort
    {
        get
        {
            if (Shot is not { Stands: >= 0 } shot)
            {
                return "";
            }

            return shot.Short < 0.005f ? "0" : TimelineLabels.Metres(shot.Short);
        }
    }

    /// <summary>
    /// Gives the timeline a stance before the reach of what it is played toward, with the limb of its first reach, else the first the
    /// setup has a limbIk node for.
    /// </summary>
    public void AddStance()
    {
        if (File is not { } file || TimelineStances.Get(file) is not null || FindTarget(file, "") is not { Length: > 0 } target)
        {
            return;
        }

        string? reached = file.Lanes.SelectMany(static lane => lane.Clips).OfType<ReachClip>().Select(static reach => reach.Limb).FirstOrDefault(static limb => limb.Length > 0);
        TimelineStances.Set(file, new TimelineStance
        {
            At = new TimelinePlace { Binding = target, Place = TimelinePlace.Reach },
            Limb = reached ?? FindIkLimb(),
        });
        Edited();
    }

    public void RemoveStance()
    {
        if (File is not { } file || TimelineStances.Get(file) is null)
        {
            return;
        }

        TimelineStances.Set(file, null);
        Edited();
    }

    /// <summary>Shows the Stance card anew.</summary>
    private void ShowStance()
    {
        _stancePlaces.Clear();
        if (File is { } file)
        {
            IEnumerable<TimelineBinding> others = file.Bindings.Where(static binding => binding.Source != TimelineBindingSource.Player).OrderBy(static binding => RankOf(binding.Source));
            foreach (TimelineBinding binding in others)
            {
                AddStancePlace(binding.Name, TimelinePlace.Reach);
                AddStancePlace(binding.Name, "");
                foreach (string place in FindPlaces(binding.Name))
                {
                    AddStancePlace(binding.Name, place);
                }
            }

            if (TimelineStances.Get(file) is { } stance)
            {
                AddStancePlace(stance.At.Binding, stance.At.Place);
            }
        }

        if (!StanceAtChoices.SequenceEqual(_stancePlaces.Keys, StringComparer.Ordinal))
        {
            StanceAtChoices = [.. _stancePlaces.Keys];
        }

        OnPropertyChanged(nameof(HasStance));
        OnPropertyChanged(nameof(StanceAt));
        OnPropertyChanged(nameof(StanceLimb));
        OnPropertyChanged(nameof(StanceDistance));
        OnPropertyChanged(nameof(StanceStands));
        OnPropertyChanged(nameof(StanceShort));
    }

    private void AddStancePlace(string binding, string place)
    {
        TimelinePlace at = new() { Binding = binding, Place = place };
        _stancePlaces.TryAdd(TimelineLabels.Target(at), at);
    }

    /// <summary>The binding the timeline is played toward, else the first that is not <paramref name="besides"/> nor the player; null for none.</summary>
    private static string? FindTarget(TimelineFile file, string besides)
    {
        TimelineBinding? target = file.Bindings.FirstOrDefault(binding => binding.Source == TimelineBindingSource.Target && binding.Name != besides)
            ?? file.Bindings.FirstOrDefault(binding => binding.Source != TimelineBindingSource.Player && binding.Name != besides);
        return target?.Name;
    }

    /// <summary>The first limb the setup has a limbIk node for, or empty.</summary>
    private string FindIkLimb() => _setup.Nodes.OfType<LimbIkNode>().Select(static node => node.Limb).FirstOrDefault(static limb => limb.Length > 0) ?? "";
}
