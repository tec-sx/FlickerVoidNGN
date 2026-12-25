using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Straylight.Engine.Input;
using Straylight.Engine.Services.Resources;
using Straylight.Framework.Elements;
using Straylight.Framework.Elements.Input;
using Straylight.Framework.Elements.Samples;
using Straylight.Framework.Elements.Templates;

namespace Straylight.Framework.UI.Preview;

/// <summary>
/// The game's views shown one at a time in place of its interface, each with its sample (<see cref="SampleReader"/>) instead of the
/// game's models: as large as a screen of any size would show them, in any of the player's sizes. The mouse, the arrow keys and Enter
/// act on them as they do in the game. A view, its style and its sample are shown again as they are saved.
/// </summary>
public sealed class ViewPreview
{
    public readonly ViewScreen Screen;
    public readonly SampleReader Samples;

    /// <summary>The paths of the views that can be shown by themselves, by the alphabet; those only others can use are left out.</summary>
    public readonly List<string> Views = new List<string>();

    /// <summary>The screen the view is tried on, in pixels; zero is the window's own. A larger one is shown smaller.</summary>
    public Vector2 Display;

    /// <summary>The player's interface size it is tried in.</summary>
    public float Size = 1;

    /// <summary>What lies behind the view, a colour as the target takes it, and whether anything does, or the game shows there.</summary>
    public Vector4 Backdrop = new Vector4(0.04f, 0.045f, 0.055f, 1);
    public bool HasBackdrop = true;

    // What covers the window at its left, its right and its top, in pixels.
    private float _left;
    private float _right;
    private float _top;

    private readonly ViewLibrary _library;
    private readonly AssemblyViews _files;
    private View? _view;

    internal ViewPreview(ViewLibrary library, AssemblyViews files)
    {
        _library = library;
        _files = files;
        Screen = new ViewScreen(library);
        Samples = new SampleReader(library);
    }

    /// <summary>Whether it is shown in place of the game's interface.</summary>
    public bool IsOn { get; set; }

    /// <summary>The view shown, or null for none.</summary>
    public string? Path { get; private set; }

    /// <summary>What it shows; null for a view that is wrong.</summary>
    public SampleModel? Sample { get; private set; }

    /// <summary>Where the screen tried lies in the window, in pixels.</summary>
    public Vector2 Corner { get; private set; }
    public Vector2 Area { get; private set; }

    /// <summary>Shows a view with its sample, as if it were opened now.</summary>
    public void Show(string path)
    {
        IsOn = true;
        Path = path;
        Sample = Samples.Read(path);
        if (_view != null)
        {
            Screen.Close(_view);
        }

        _view = null;
        if (Sample != null)
        {
            _view = Screen.Show(path, Sample, 0);
        }
    }

    /// <summary>
    /// Shows the view a person calls by its path or its name, with or without the ending, or for no name the first there is; one there
    /// isn't is a <see cref="ResourceException"/>.
    /// </summary>
    public void Open(string name)
    {
        IsOn = true;
        FindViews();
        if (name.Length == 0)
        {
            if (Views.Count > 0)
            {
                Show(Views[0]);
            }

            return;
        }

        string? view = Find(name);
        if (view == null)
        {
            throw new ResourceException(name, "There is no view '" + name + "' that can be shown by itself; --views lists them.", null);
        }

        Show(view);
    }

    /// <summary>Gives the screen back to the game's interface.</summary>
    public void Close()
    {
        IsOn = false;
        Path = null;
        Sample = null;
        if (_view != null)
        {
            Screen.Close(_view);
            _view = null;
        }
    }

    /// <summary>
    /// Writes a sample beside each view a screen shows now that has none and is written on this disk, with what its models say; how many
    /// it wrote.
    /// </summary>
    public int KeepSamples(ViewScreen screen)
    {
        SampleWriter writer = new SampleWriter(_library);
        for (int i = 0; i < screen.Views.Count; i++)
        {
            View view = screen.Views[i];
            if (view.IsVisible && view.Model != null && view.FilePath != null)
            {
                writer.Write(view.FilePath, view.Model);
            }
        }

        int count = 0;
        foreach (KeyValuePair<string, string> sample in writer.Files)
        {
            string file = sample.Key.Remove(sample.Key.Length - SampleReader.Extension.Length) + ViewFiles.ViewExtension;
            string? source = _files.FindSource(file);
            if (source == null || _files.FindSource(sample.Key) != null)
            {
                continue;
            }

            string path = System.IO.Path.ChangeExtension(source, SampleReader.Extension);
            File.WriteAllText(path, sample.Value);
            count++;
        }

        return count;
    }

    /// <summary>The whole window is the view's again.</summary>
    public void Uncover()
    {
        _left = 0;
        _right = 0;
        _top = 0;
    }

    /// <summary>Has the view keep off a panel that lies over it, beside it at the side with more room, and off a bar along the top, in pixels.</summary>
    public void KeepOff(Vector2 at, Vector2 size, float width, float bar)
    {
        _top = bar;
        if (at.X + (size.X / 2) < width / 2)
        {
            _left = MathF.Max(_left, at.X + size.X);
        }
        else
        {
            _right = MathF.Max(_right, width - at.X);
        }
    }

    /// <summary>Lists the views there are now.</summary>
    public void FindViews()
    {
        Views.Clear();
        List<string> all = _library.Files.GetViews();
        for (int i = 0; i < all.Count; i++)
        {
            if (!_library.Files.IsPart(all[i]))
            {
                Views.Add(all[i]);
            }
        }
    }

    // A style alone changes how it looks and not what it reads, so what was tried in the sample's values stays.
    internal void Reload(List<string> saved)
    {
        if (!IsOn)
        {
            return;
        }

        FindViews();
        bool isAnew = Sample == null;
        for (int i = 0; i < saved.Count; i++)
        {
            isAnew |= !saved[i].EndsWith(ViewFiles.StyleExtension, StringComparison.Ordinal);
        }

        if (isAnew && Path != null)
        {
            Show(Path);
        }
    }

    // As large as the screen tried shows it, in the middle of the room there is, and smaller where it doesn't fit.
    internal void Fit(int width, int height, Vector2 layout)
    {
        Vector2 window = new Vector2(width, height);
        Vector2 display = Display;
        if (display.X < 1 || display.Y < 1)
        {
            display = window;
        }

        float scale = MathF.Min(display.X / layout.X, display.Y / layout.Y) * Size;
        Vector2 size = display / scale;
        Vector2 room = new Vector2(MathF.Max(window.X - _left - _right, window.X / 4), window.Y - _top);
        float fit = MathF.Min(MathF.Min(room.X / display.X, room.Y / display.Y), 1);
        Area = new Vector2(MathF.Round(display.X * fit), MathF.Round(display.Y * fit));
        Corner = new Vector2(MathF.Floor(_left + ((room.X - Area.X) / 2)), MathF.Floor(_top + ((room.Y - Area.Y) / 2)));
        Screen.Resize(size, scale * fit);
    }

    internal void Press(Key key)
    {
        switch (key)
        {
            case Key.Left:
                Screen.Step(FocusDirectionType.Left);
                break;
            case Key.Right:
                Screen.Step(FocusDirectionType.Right);
                break;
            case Key.Up:
                Screen.Step(FocusDirectionType.Up);
                break;
            case Key.Down:
                Screen.Step(FocusDirectionType.Down);
                break;
            case Key.Enter:
                Screen.Accept();
                break;
        }
    }

    private string? Find(string name)
    {
        string file = name;
        if (!name.EndsWith(ViewFiles.ViewExtension, StringComparison.Ordinal))
        {
            file = name + ViewFiles.ViewExtension;
        }

        for (int i = 0; i < Views.Count; i++)
        {
            if (Views[i].Equals(file, StringComparison.OrdinalIgnoreCase) || Views[i].EndsWith("/" + file, StringComparison.OrdinalIgnoreCase))
            {
                return Views[i];
            }
        }

        return null;
    }
}
