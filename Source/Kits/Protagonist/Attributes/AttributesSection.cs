using System.Collections.Generic;
using Straylight.Framework.Rules;
using Straylight.Framework.Saves;
using Straylight.Kits.Attributes.Numbers;
using Straylight.Kits.Attributes.Rolls;

namespace Straylight.Kits.Attributes;

/// <summary>The kit's share of a save: the kept people's sheets and how every check went. Other sheets are saved with their scenes.</summary>
public sealed class AttributesSection : SaveSection
{
    private readonly Sheets _sheets;
    private readonly Checks _checks;

    public AttributesSection(Sheets sheets, Checks checks)
    {
        _sheets = sheets;
        _checks = checks;
    }

    public override string Name
    {
        get
        {
            return "attributes";
        }
    }

    public override int Version
    {
        get
        {
            return 1;
        }
    }

    public override void Write(SaveWriter writer)
    {
        IReadOnlyList<Sheet> sheets = _sheets.All;
        int kept = 0;
        for (int i = 0; i < sheets.Count; i++)
        {
            if (sheets[i].IsKept)
            {
                kept++;
            }
        }

        writer.Write(kept);
        for (int i = 0; i < sheets.Count; i++)
        {
            if (sheets[i].IsKept)
            {
                writer.Write(sheets[i].Definition!.Id);
                _sheets.Save(sheets[i], writer);
            }
        }

        _checks.Save(writer);
    }

    public override void Read(ref SaveReader reader, int version)
    {
        _sheets.Reset();
        int kept = reader.ReadCount(4);
        for (int i = 0; i < kept; i++)
        {
            Tag person = reader.ReadTag();
            Sheet? sheet = _sheets.Find(person);
            _sheets.Load(sheet, ref reader);
        }

        _checks.Load(ref reader);
    }

    public override void Reset()
    {
        _sheets.Reset();
        _checks.Reset();
    }
}
