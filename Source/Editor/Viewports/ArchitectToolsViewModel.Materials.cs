using System;
using System.Collections.Generic;

using Straylight.Editor.Core.Architect;
using Straylight.Editor.Core.Inspector;

namespace Straylight.Editor.Viewports;

/// <content>What the building is drawn with: a file each for its outside, its rooms, its floors and its trim.</content>
public sealed partial class ArchitectToolsViewModel
{
    public AssetPickerViewModel OutsideMaterial { get; }

    public AssetPickerViewModel InsideMaterial { get; }

    public AssetPickerViewModel FloorMaterial { get; }

    public AssetPickerViewModel TrimMaterial { get; }

    private void RefreshMaterials(ArchitectMode mode)
    {
        OutsideMaterial.Current = mode.Plan.Material;
        InsideMaterial.Current = mode.Plan.InsideMaterial;
        FloorMaterial.Current = mode.Plan.FloorMaterial;
        TrimMaterial.Current = mode.Plan.TrimMaterial;
    }

    private IReadOnlyList<string> FindMaterials()
    {
        return _viewport.Scene.Game.Engine.Resources.List(string.Empty, "*.slmat");
    }

    private void ChooseOutside(string? path)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.Plan.Material = path ?? string.Empty;
            mode.Apply("Change the outside's material");
        }
    }

    private void ChooseInside(string? path)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.Plan.InsideMaterial = path ?? string.Empty;
            mode.Apply("Change the rooms' material");
        }
    }

    private void ChooseFloor(string? path)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.Plan.FloorMaterial = path ?? string.Empty;
            mode.Apply("Change the floors' material");
        }
    }

    private void ChooseTrim(string? path)
    {
        ArchitectMode? mode = _viewport.Architect;
        if (mode is not null)
        {
            mode.Plan.TrimMaterial = path ?? string.Empty;
            mode.Apply("Change the trim's material");
        }
    }
}
