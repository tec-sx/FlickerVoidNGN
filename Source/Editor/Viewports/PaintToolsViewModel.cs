using System;
using System.Collections.Generic;
using System.ComponentModel;

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Core.Paint;
using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

/// <summary>
/// The Tool tab in Paint, headed by the tool in hand: its cards, and the layers of what is selected in their order, the one in hand
/// moved, taken away or given another material.
/// </summary>
public sealed partial class PaintToolsViewModel : ToolPanelViewModel
{
    private static readonly PaintTabType[] BrushTabs = new PaintTabType[] { PaintTabType.Brush, PaintTabType.Layers };
    private static readonly PaintTabType[] DecalTabs = new PaintTabType[] { PaintTabType.Decal, PaintTabType.Layers };

    private readonly ViewportViewModel _viewport;
    private ModeToolGroup? _group;

    public PaintToolsViewModel(ViewportViewModel viewport)
        : base(viewport.Paint)
    {
        _viewport = viewport;
        Settings = PaintTools.FindSettings(viewport.Tools.Paint);
        Settings.Show(viewport.Paint);
        Settings.PropertyChanged += FollowSettings;
        Func<IReadOnlyList<string>> find = Settings.FindMaterials;
        Action<string?> chosen = ChangeMaterial;
        LayerMaterial = new AssetPickerViewModel(find, false, chosen);
        Refresh();
    }

    /// <summary>The kind of the tool in hand, or of the last one, and the layers.</summary>
    public IReadOnlyList<PaintTabType> Tabs { get; private set; } = BrushTabs;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsToolTab), nameof(IsLayersTab))]
    public partial PaintTabType Tab { get; set; }

    public bool IsToolTab
    {
        get { return Tab != PaintTabType.Layers; }
    }

    public bool IsLayersTab
    {
        get { return Tab == PaintTabType.Layers; }
    }

    /// <summary>The layers of what is selected, which the tiles and the list show.</summary>
    public PaintToolSettings Settings { get; }

    public bool HasLayers
    {
        get { return Settings.Layers.Count > 0; }
    }

    /// <summary>What the list says when it is empty.</summary>
    public string EmptyText
    {
        get { return Settings.Thing is null ? "Nothing selected" : "No layers"; }
    }

    /// <summary>The layer whose material is in hand; null when what is selected has none of it.</summary>
    public CoatLayerRow? Layer
    {
        get
        {
            // Of two alike the lower one, as the brush has it.
            for (int index = Settings.Layers.Count - 1; index >= 0; index--)
            {
                if (Settings.Layers[index].Tile.IsChosen)
                {
                    return Settings.Layers[index];
                }
            }

            return null;
        }

        set
        {
            if (value is not null && value.Tile.Material.Length > 0)
            {
                Settings.Material = value.Tile.Material;
            }
        }
    }

    /// <summary>What the chosen layer is painted with; another material keeps its paint.</summary>
    public AssetPickerViewModel LayerMaterial { get; }

    public bool CanRaise
    {
        get { return Layer is not null && Layer.Number < Settings.Layers.Count; }
    }

    public bool CanLower
    {
        get { return Layer is not null && Layer.Number > 1; }
    }

    public string OverText
    {
        get { return CanRaise ? "Lay it over " + FindName(Layer!.Number + 1) : string.Empty; }
    }

    public string UnderText
    {
        get { return CanLower ? "Lay it under " + FindName(Layer!.Number - 1) : string.Empty; }
    }

    /// <summary>Once a frame: the layers it shows follow the scene, which only the brushes see to otherwise.</summary>
    public void Follow()
    {
        if (IsLayersTab && Panel != Settings)
        {
            Settings.Follow();
        }
    }

    /// <summary>A tool of another kind comes with its own tab.</summary>
    public override void Refresh()
    {
        ModeToolGroup? group = _viewport.Paint.Group;
        if (group is not null && group != _group)
        {
            _group = group;
            Tabs = group.Name == PaintTools.DecalGroup ? DecalTabs : BrushTabs;
            OnPropertyChanged(nameof(Tabs));
            Tab = Tabs[0];
        }

        base.Refresh();
    }

    [RelayCommand]
    public void RaiseLayer()
    {
        if (CanRaise)
        {
            MoveLayer(Layer!.Number + 1);
        }
    }

    [RelayCommand]
    public void LowerLayer()
    {
        if (CanLower)
        {
            MoveLayer(Layer!.Number - 1);
        }
    }

    /// <summary>Takes the chosen layer and its paint off what is selected.</summary>
    [RelayCommand]
    public void RemoveLayer()
    {
        if (Layer is not null)
        {
            _viewport.Paint.Coats.RemoveLayer(Settings.Thing!, Layer.Number);
        }
    }

    private void MoveLayer(int number)
    {
        _viewport.Paint.Coats.MoveLayer(Settings.Thing!, Layer!.Number, number);
    }

    private void ChangeMaterial(string? material)
    {
        if (Layer is null || material is null)
        {
            return;
        }

        if (_viewport.Paint.Coats.SetMaterial(Settings.Thing!, Layer.Number, material))
        {
            Settings.Material = material;
            return;
        }

        string name = System.IO.Path.GetFileNameWithoutExtension(material);
        _viewport.Warn(Settings.ThingName + " has a layer of " + name + " already.");
        LayerMaterial.Current = Layer.Tile.Material;
    }

    private string FindName(int number)
    {
        return Settings.Layers[Settings.Layers.Count - number].Tile.Name;
    }

    private void FollowSettings(object? sender, PropertyChangedEventArgs e)
    {
        LayerMaterial.Current = Layer is null ? null : Layer.Tile.Material;
        Refresh();
    }
}
