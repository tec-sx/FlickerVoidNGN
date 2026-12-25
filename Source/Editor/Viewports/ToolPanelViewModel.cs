using System;

using CommunityToolkit.Mvvm.ComponentModel;

using Straylight.Editor.Core.Viewports;

namespace Straylight.Editor.Viewports;

/// <summary>What the Tool tab shows for any mode with tools: the tool in hand, its brush and the panel of its own.</summary>
public abstract class ToolPanelViewModel : ObservableObject
{
    private readonly ToolMode _mode;
    private bool _isBrushOpen = true;

    protected ToolPanelViewModel(ToolMode mode)
    {
        _mode = mode;
        mode.Changed += Refresh;
    }

    public string Title
    {
        get
        {
            if (_mode.Tool is null)
            {
                return "Select";
            }

            return _mode.Tool.Name;
        }
    }

    public string Icon
    {
        get
        {
            if (_mode.Tool is null)
            {
                return nameof(LucideIcons.Select);
            }

            return _mode.Tool.Icon;
        }
    }

    /// <summary>The key that takes the tool, beside its name.</summary>
    public string? Key
    {
        get
        {
            if (_mode.Tool is null)
            {
                return "Esc";
            }

            return _mode.Tools.FindGesture(_mode.Tool);
        }
    }

    /// <summary>What to do with the tool in hand, or without one.</summary>
    public string Hint
    {
        get
        {
            if (_mode.Tool is null)
            {
                return _mode.IdleHint;
            }

            return _mode.Tool.Hint;
        }
    }

    public bool ShowsBrush
    {
        get { return _mode.Tool is not null && _mode.Tool.UsesBrush; }
    }

    /// <summary>Whether the brush's rows show under its numbers.</summary>
    public virtual bool IsBrushOpen
    {
        get { return _isBrushOpen; }
        set
        {
            _isBrushOpen = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The rows of the tool in hand, whose view a data template gives.</summary>
    public object? Panel
    {
        get
        {
            if (_mode.Tool is null)
            {
                return null;
            }

            return _mode.Tool.Panel;
        }
    }

    public double Size
    {
        get { return Math.Round(_mode.Radius, 2); }
        set { _mode.Radius = (float)value; }
    }

    public double LeastSize
    {
        get { return Math.Round(_mode.LeastRadius, 2); }
    }

    public double MostSize
    {
        get { return _mode.MostRadius; }
    }

    public double Strength
    {
        get { return Math.Round(_mode.Strength * 100); }
        set { _mode.Strength = (float)value / 100; }
    }

    public double Falloff
    {
        get { return Math.Round(_mode.Falloff * 100); }
        set { _mode.Falloff = (float)value / 100; }
    }

    public string BrushSummary
    {
        get { return Size.ToString("0.##") + " m, " + Strength.ToString("0") + " %"; }
    }

    /// <summary>Reads the mode again: another tool, brush or thing it works on.</summary>
    public virtual void Refresh()
    {
        OnPropertyChanged(string.Empty);
    }
}
