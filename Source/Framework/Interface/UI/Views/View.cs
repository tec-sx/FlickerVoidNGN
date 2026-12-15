using System;

namespace Straylight.Framework.Interface.UI.Views;

/// <summary>
/// A view loaded from its XAML, bound to its view model: the object its bindings read (never a bare <c>object</c>, which Noesis can't
/// bind to). It shows once it is added to the layers, the HUD, the markers or a menu; disposing it takes it off them.
/// </summary>
public sealed class View : IDisposable
{
    /// <summary>The XAML's path in its source.</summary>
    public readonly string Path;

    /// <summary>
    /// The model of a view that binds nothing of its own, its children bringing theirs. Noesis reads every property of a model,
    /// and it can't read an indexer by number under NativeAOT, so a view is never its own model.
    /// </summary>
    internal static readonly object NoModel = new Unbound();

    internal readonly Noesis.FrameworkElement Root;

    /// <summary>The element it is added to, or null while it shows nowhere.</summary>
    internal Noesis.Panel? Parent;

    private readonly object _viewModel;
    private bool _disposed;

    internal View(string path, Noesis.FrameworkElement root, object viewModel)
    {
        Path = path;
        Root = root;
        _viewModel = viewModel;
        root.DataContext = viewModel;
    }

    public object ViewModel
    {
        get
        {
            return _viewModel;
        }
    }

    /// <summary>Hidden, it keeps its place and its data but is neither laid out, drawn nor hit.</summary>
    public bool IsVisible
    {
        get
        {
            return Root.Visibility == Noesis.Visibility.Visible;
        }

        set
        {
            Noesis.Visibility visibility = Noesis.Visibility.Collapsed;
            if (value)
            {
                visibility = Noesis.Visibility.Visible;
            }

            Root.Visibility = visibility;
        }
    }

    public bool IsDisposed
    {
        get
        {
            return _disposed;
        }
    }

    /// <summary>Takes it off what it was added to and lets go of its view model.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        Detach();
        Root.DataContext = null;
    }

    /// <summary>Takes it off the element it was added to.</summary>
    internal void Detach()
    {
        if (Parent is null)
        {
            return;
        }

        Parent.Children.Remove(Root);
        Parent = null;
    }

    /// <summary>Adds it to an element; throws when it shows somewhere already or was disposed.</summary>
    internal void Attach(Noesis.Panel parent, int index)
    {
        if (_disposed)
        {
            throw new ObjectDisposedException(Path);
        }

        if (Parent is not null)
        {
            throw new InvalidOperationException(Path + " shows somewhere already; remove it first.");
        }

        parent.Children.Insert(index, Root);
        Parent = parent;
    }

    /// <summary>A model with nothing to bind.</summary>
    private sealed class Unbound
    {
    }
}
