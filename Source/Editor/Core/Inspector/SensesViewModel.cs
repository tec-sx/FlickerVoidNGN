using System.Collections.Generic;
using System.Globalization;

using CommunityToolkit.Mvvm.ComponentModel;

namespace Straylight.Editor.Core.Inspector;

/// <summary>What somebody makes of what they sense: how fast they grow sure and calm drawn over time, then every field with its unit.</summary>
public sealed class SensesViewModel : ObservableObject
{
    private readonly NumberFieldViewModel _remember;

    private SensesViewModel(IReadOnlyList<FieldViewModel> rows, NumberFieldViewModel notice, NumberFieldViewModel hold, NumberFieldViewModel calm,
        NumberFieldViewModel remember)
    {
        Rows = rows;
        NoticeSeconds = notice;
        HoldSeconds = hold;
        CalmSeconds = calm;
        _remember = remember;
    }

    public NumberFieldViewModel NoticeSeconds { get; }

    public NumberFieldViewModel HoldSeconds { get; }

    public NumberFieldViewModel CalmSeconds { get; }

    public IReadOnlyList<FieldViewModel> Rows { get; }

    public string Summary
    {
        get
        {
            string sure = "sure in " + Write(NoticeSeconds.Value) + " s · ";
            string calms = "never calms · ";
            if (CalmSeconds.Value > 0)
            {
                calms = "calms in " + Write(CalmSeconds.Value) + " s · ";
            }

            string remembers = "never forgets";
            if (_remember.Value > 0)
            {
                remembers = "remembers " + Write(_remember.Value) + " h";
            }

            return sure + calms + remembers;
        }
    }

    internal static SensesViewModel? Create(Dictionary<string, FieldViewModel> fields)
    {
        NumberFieldViewModel? notice = fields.GetValueOrDefault("noticeSeconds") as NumberFieldViewModel;
        NumberFieldViewModel? hold = fields.GetValueOrDefault("holdSeconds") as NumberFieldViewModel;
        NumberFieldViewModel? calm = fields.GetValueOrDefault("calmSeconds") as NumberFieldViewModel;
        NumberFieldViewModel? remember = fields.GetValueOrDefault("rememberHours") as NumberFieldViewModel;
        if (notice is null || hold is null || calm is null || remember is null)
        {
            return null;
        }

        List<FieldViewModel> rows = new List<FieldViewModel>(fields.Values);
        return new SensesViewModel(rows, notice, hold, calm, remember);
    }

    private static string Write(double value)
    {
        return value.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
