using System;
using System.Collections.Generic;
using System.IO;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Inspector;
using Straylight.Editor.Game;
using Straylight.Engine.Graphics.Materials;
using Straylight.Engine.Graphics.Textures;
using Straylight.Engine.Services.Resources;

namespace Straylight.Editor.Core.Paint;

/// <summary>
/// The materials a tool of the Paint mode lays, as tiles with a picture each: those the scene has, the one in hand among them, and
/// another picked from the project's files. The one in hand stays as the tool goes from thing to thing.
/// </summary>
public abstract partial class PaintPalette : ObservableObject
{
    // The editor's own files, such as the material its preview shows.
    private const string EditorFolder = "Editor/";

    // Every tile made so far, so one that comes back has its picture.
    private readonly Dictionary<string, PaintTile> _made = new Dictionary<string, PaintTile>(ResourcePath.Comparer);
    private PaintMode? _mode;
    private PaintPreview? _preview;
    private EditorView? _drawnBy;
    private bool _isOld;

    protected PaintPalette()
    {
        Func<IReadOnlyList<string>> find = FindMaterials;
        Action<string?> picked = Pick;
        Picker = new AssetPickerViewModel(find, false, picked);
        Cells = new object[] { Picker };
    }

    /// <summary>The file of the material in hand; empty for none.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(MaterialName))]
    public partial string Material { get; set; } = string.Empty;

    /// <summary>The material in hand as its file is called.</summary>
    public string MaterialName
    {
        get { return Path.GetFileNameWithoutExtension(Material); }
    }

    public IReadOnlyList<PaintTile> Tiles { get; private set; } = Array.Empty<PaintTile>();

    /// <summary>What picks another material for the hand, and what its tile says.</summary>
    public AssetPickerViewModel Picker { get; }

    public abstract string PickerName { get; }

    /// <summary>The tiles and, after them, the picker, as the panel lays them out.</summary>
    public IReadOnlyList<object> Cells { get; private set; }

    protected PaintMode Mode
    {
        get { return _mode!; }
    }

    /// <summary>Reads the tiles again when the scene or what is selected changed, and draws one more picture, so many never hold the view up.</summary>
    public void Follow()
    {
        EditorView view = Mode.Scene.View;
        if (view.IsPlaying)
        {
            return;
        }

        if (_isOld)
        {
            _isOld = false;
            Mode.Scene.ShowChanges();
            Read();
        }

        FollowGame(view);
        DrawPicture();
    }

    /// <summary>The project's materials.</summary>
    public IReadOnlyList<string> FindMaterials()
    {
        List<string> materials = new List<string>();
        string[] files = Mode.Scene.Game.Engine.Resources.List(string.Empty, "*" + MaterialFile.Extension);
        for (int index = 0; index < files.Length; index++)
        {
            if (!files[index].StartsWith(EditorFolder, StringComparison.OrdinalIgnoreCase))
            {
                materials.Add(files[index]);
            }
        }

        return materials;
    }

    internal void Show(PaintMode mode)
    {
        if (_mode != mode)
        {
            _mode = mode;
            mode.Scene.Opened += MarkOld;
            mode.Scene.Edited += MarkOld;
            mode.Scene.EntitiesChanged += MarkOld;
            mode.Scene.Selection.Changed += MarkOld;
        }

        MarkOld();
        OnPropertyChanged(string.Empty);
    }

    /// <summary>Adds a tile of every material of the tool's kind that the scene has, each once (<see cref="Add"/>).</summary>
    protected abstract void Collect(List<PaintTile> tiles);

    protected abstract TilePicture? Draw(PaintPreview preview, PaintTile tile);

    /// <summary>Another material was taken in hand, by its tile or the picker.</summary>
    protected virtual void Taken()
    {
    }

    /// <summary>Adds the material's tile, with the number of its layer or 0, unless it is there already.</summary>
    protected void Add(List<PaintTile> tiles, string material, int number)
    {
        PaintTile tile = FindTile(material);
        if (!tiles.Contains(tile))
        {
            tile.Number = number;
            tiles.Add(tile);
        }
    }

    protected PaintTile FindTile(string material)
    {
        PaintTile? tile;
        if (!_made.TryGetValue(material, out tile))
        {
            tile = new PaintTile(this, material);
            _made.Add(material, tile);
        }

        return tile;
    }

    private void MarkOld()
    {
        _isOld = true;
    }

    private void Pick(string? material)
    {
        if (material is not null)
        {
            Material = material;
        }
    }

    partial void OnMaterialChanged(string value)
    {
        MarkOld();
        MarkChosen();
        Taken();
        _mode?.Notify();
    }

    private void Read()
    {
        List<PaintTile> tiles = new List<PaintTile>();
        Collect(tiles);
        if (Material.Length > 0)
        {
            Add(tiles, Material, 0);
        }
        else if (tiles.Count > 0)
        {
            Material = tiles[0].Material;
        }

        bool isSame = tiles.Count == Tiles.Count;
        for (int index = 0; isSame && index < tiles.Count; index++)
        {
            isSame = tiles[index] == Tiles[index];
        }

        if (!isSame)
        {
            List<object> cells = new List<object>(tiles);
            cells.Add(Picker);
            Tiles = tiles;
            Cells = cells;
        }

        MarkChosen();
        OnPropertyChanged(string.Empty);
    }

    private void MarkChosen()
    {
        foreach (PaintTile tile in _made.Values)
        {
            tile.IsChosen = tile.Material.Length > 0 && ResourcePath.Comparer.Equals(tile.Material, Material);
        }
    }

    // Another game draws every picture anew, as does a file of a material changed in the one shown.
    private void FollowGame(EditorView view)
    {
        if (view == _drawnBy)
        {
            return;
        }

        if (_drawnBy is not null)
        {
            _drawnBy.Game.Engine.Resources.Changed -= FollowFile;
        }

        _drawnBy = view;
        view.Game.Engine.Resources.Changed += FollowFile;
        MarkUndrawn();
    }

    private void FollowFile(string path)
    {
        string extension = Path.GetExtension(path);
        bool isPart = extension is MaterialFile.Extension or MasterFile.Extension or DdsFile.Extension;
        if (isPart && !path.StartsWith(EditorFolder, StringComparison.OrdinalIgnoreCase))
        {
            MarkUndrawn();
        }
    }

    private void MarkUndrawn()
    {
        foreach (PaintTile tile in _made.Values)
        {
            tile.IsDrawn = false;
        }
    }

    private void DrawPicture()
    {
        for (int index = 0; index < Tiles.Count; index++)
        {
            PaintTile tile = Tiles[index];
            if (!tile.IsDrawn)
            {
                if (_preview is null)
                {
                    _preview = new PaintPreview(Mode.Scene);
                }

                tile.IsDrawn = true;
                tile.Picture = Draw(_preview, tile);
                return;
            }
        }
    }
}
