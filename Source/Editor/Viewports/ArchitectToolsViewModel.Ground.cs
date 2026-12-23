using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Landscape;
using Straylight.Extensions.Architect.Plans;
using Straylight.Extensions.Terrain;

namespace Straylight.Editor.Viewports;

/// <content>What the building does to the ground under it.</content>
public sealed partial class ArchitectToolsViewModel
{
    private readonly LayerChoices _siteLayers = new LayerChoices();

    /// <summary>Whether the scene has a ground the building can change.</summary>
    public bool HasGround
    {
        get { return FindGround() is not null; }
    }

    public bool HasCellar
    {
        get { return _viewport.Architect?.Plan.GetGround() > 0; }
    }

    public bool LevelsGround
    {
        get { return GetSite()?.Flatten ?? false; }
        set
        {
            PlanSite? site = GetSite();
            if (site is not null && !_refreshing && site.Flatten != value)
            {
                site.Flatten = value;
                Apply("Level the ground under the house");
            }
        }
    }

    public double SiteMargin
    {
        get { return GetSite()?.Margin ?? PlanSite.DefaultMargin; }
        set
        {
            PlanSite? site = GetSite();
            if (site is not null && !_refreshing)
            {
                site.Margin = (float)Math.Clamp(value, 0, 10);
                Apply("Set how far the level ground reaches");
            }
        }
    }

    public double SiteBank
    {
        get { return GetSite()?.Bank ?? PlanSite.DefaultBank; }
        set
        {
            PlanSite? site = GetSite();
            if (site is not null && !_refreshing)
            {
                site.Bank = (float)Math.Clamp(value, 0, 20);
                Apply("Set the bank round the level ground");
            }
        }
    }

    public double SiteStep
    {
        get { return GetSite()?.Step ?? PlanSite.DefaultStep; }
        set
        {
            PlanSite? site = GetSite();
            if (site is not null && !_refreshing)
            {
                site.Step = (float)Math.Clamp(value, 0.02, 0.35);
                Apply("Set how high the floor stands over the ground");
            }
        }
    }

    public IReadOnlyList<string> SiteLayers
    {
        get
        {
            string used = GetSite()?.Layer ?? string.Empty;
            TerrainTable? ground = FindGround();
            return _siteLayers.Find(ground, used);
        }
    }

    public int SiteLayerIndex
    {
        get
        {
            string used = GetSite()?.Layer ?? string.Empty;
            return LayerChoices.IndexOf(SiteLayers, used);
        }
        set
        {
            PlanSite? site = GetSite();
            IReadOnlyList<string> layers = SiteLayers;
            if (site is null || _refreshing || value < 0 || value >= layers.Count || value == SiteLayerIndex)
            {
                return;
            }

            site.Layer = string.Empty;
            if (value > 0)
            {
                site.Layer = layers[value];
            }

            Apply("Paint the ground round the house");
        }
    }

    private PlanSite? GetSite()
    {
        return _viewport.Architect?.Plan.Site;
    }

    private TerrainTable? FindGround()
    {
        TerrainExtension? extension;
        _viewport.Scene.Game.Modules.TryGet(out extension);
        if (extension is null || !extension.Table.HasGround)
        {
            return null;
        }

        return extension.Table;
    }
}
