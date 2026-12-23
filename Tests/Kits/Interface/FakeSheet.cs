using System.Collections.Generic;
using System.Globalization;
using Straylight.Kits.Interface.Pages;

namespace Straylight.Kits.Interface.Tests;

/// <summary>Health and Breath under Body, each with a button, their value the times the page was filled.</summary>
public sealed class FakeSheet : SheetSource
{
    private int _fills;

    public List<string> Acted { get; } = new List<string>();

    public override void Fill(SheetContent page)
    {
        _fills++;
        string value = _fills.ToString(CultureInfo.InvariantCulture);
        page.Add("Health", "Body", "Health", value).Action = "Learn";
        page.Add("Breath", "Body", "Breath", value).Action = "Learn";
    }

    public override void Act(SheetLine line)
    {
        Acted.Add(line.Name);
    }
}
