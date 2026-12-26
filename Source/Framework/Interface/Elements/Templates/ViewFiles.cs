using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>
/// Where the files of views and styles are read from; each is read once until it is said to have changed. The styles in the folder
/// <c>Themes</c> are every view's: <c>Theme.slstyle</c>, then the others by their names, the later having the last word.
/// </summary>
public abstract class ViewFiles
{
    public const string ViewExtension = ".slview";
    public const string StyleExtension = ".slstyle";

    private const string ThemeFolder = "Themes/";
    private const string FirstTheme = ThemeFolder + "Theme" + StyleExtension;

    private readonly Dictionary<string, MarkupElement> _views = new Dictionary<string, MarkupElement>(StringComparer.Ordinal);
    private readonly Dictionary<string, StyleSheet> _sheets = new Dictionary<string, StyleSheet>(StringComparer.Ordinal);
    private readonly Dictionary<string, StyleBook> _books = new Dictionary<string, StyleBook>(StringComparer.Ordinal);
    private List<string>? _paths;
    private StyleBook? _theme;

    /// <summary>What a file holds, or null when there is none.</summary>
    public abstract string? ReadText(string path);

    /// <summary>What a file of another kind holds, such as a font, or null when there is none.</summary>
    public abstract byte[]? ReadBytes(string path);

    /// <summary>Adds the paths of all files there are, such as <c>Pages/Items.slview</c>, one more than once too.</summary>
    protected abstract void List(List<string> paths);

    /// <summary>The paths of all views there are, by the alphabet.</summary>
    public List<string> GetViews()
    {
        List<string> views = new List<string>();
        List<string> paths = GetPaths();
        for (int i = 0; i < paths.Count; i++)
        {
            if (paths[i].EndsWith(ViewExtension, StringComparison.Ordinal))
            {
                views.Add(paths[i]);
            }
        }

        return views;
    }

    /// <summary>Whether there is a file of a path.</summary>
    public bool HasView(string path)
    {
        return GetPaths().BinarySearch(path, StringComparer.Ordinal) >= 0;
    }

    /// <summary>Whether a view is only for others to use: it takes what they give it, or has a place for what they put in it.</summary>
    public bool IsPart(string path)
    {
        try
        {
            MarkupElement view = GetView(path);
            return TakesAnything(view);
        }
        catch (MarkupException)
        {
            return false;
        }
    }

    /// <summary>
    /// The file of the view a tag names, or null: the one beside the file that uses it, or the one there is in any folder. More than one
    /// elsewhere is a <see cref="MarkupException"/>.
    /// </summary>
    public string? FindView(MarkupElement tag)
    {
        string file = tag.Name + ViewExtension;
        string beside = tag.Path.Remove(tag.Path.LastIndexOf('/') + 1) + file;
        if (HasView(beside))
        {
            return beside;
        }

        List<string> paths = GetPaths();
        string end = "/" + file;
        string? found = null;
        for (int i = 0; i < paths.Count; i++)
        {
            if (paths[i] != file && !paths[i].EndsWith(end, StringComparison.Ordinal))
            {
                continue;
            }

            if (found != null)
            {
                throw new MarkupException(tag, "there are two views called " + tag.Name + ", " + found + " and " + paths[i] + ".");
            }

            found = paths[i];
        }

        return found;
    }

    /// <summary>Reads everything again at its next use.</summary>
    public void Forget()
    {
        _views.Clear();
        _sheets.Clear();
        _books.Clear();
        _paths = null;
        _theme = null;
    }

    /// <summary>A view's file, read; a <see cref="MarkupException"/> when there is none.</summary>
    internal MarkupElement GetView(string path)
    {
        MarkupElement? view;
        if (!_views.TryGetValue(path, out view))
        {
            string text = GetText(path, null);
            view = MarkupReader.Read(text, path);
            _views.Add(path, view);
        }

        return view;
    }

    /// <summary>A style's file, read; the place that asks for it is told when there is none.</summary>
    internal StyleSheet GetSheet(string path, StyleDeclaration? asked)
    {
        StyleSheet? sheet;
        if (!_sheets.TryGetValue(path, out sheet))
        {
            string text = GetText(path, asked);
            sheet = StyleReader.Read(text, path);
            _sheets.Add(path, sheet);
        }

        return sheet;
    }

    /// <summary>The rules of all themes together.</summary>
    internal StyleBook GetTheme()
    {
        if (_theme == null)
        {
            List<string> themes = FindThemes();
            _theme = new StyleBook(this, themes, null);
        }

        return _theme;
    }

    /// <summary>The rules in the style's file beside a view's, or null when it has none.</summary>
    internal StyleBook? FindBook(string viewPath)
    {
        string name = viewPath.Substring(0, viewPath.Length - ViewExtension.Length);
        string path = name + StyleExtension;
        StyleBook? book;
        if (_books.TryGetValue(path, out book))
        {
            return book;
        }

        if (!_sheets.ContainsKey(path))
        {
            string? text = ReadText(path);
            if (text == null)
            {
                return null;
            }

            StyleSheet sheet = StyleReader.Read(text, path);
            _sheets.Add(path, sheet);
        }

        List<string> paths = new List<string>();
        paths.Add(path);
        StyleBook theme = GetTheme();
        book = new StyleBook(this, paths, theme);
        _books.Add(path, book);
        return book;
    }

    private string GetText(string path, StyleDeclaration? asked)
    {
        string? text = ReadText(path);
        if (text != null)
        {
            return text;
        }

        if (asked != null)
        {
            throw new MarkupException(asked.Path, asked.Line, asked.Column, "there is no file '" + path + "'.");
        }

        throw new MarkupException(path, 1, 1, "there is no such file.");
    }

    private static bool TakesAnything(MarkupElement element)
    {
        if (element.Name == "Slot")
        {
            return true;
        }

        for (int i = 0; i < element.Attributes.Count; i++)
        {
            if (element.Attributes[i].Value.IndexOf("{$", StringComparison.Ordinal) >= 0 || element.Attributes[i].Value.IndexOf("{!$", StringComparison.Ordinal) >= 0)
            {
                return true;
            }
        }

        for (int i = 0; i < element.Children.Count; i++)
        {
            if (TakesAnything(element.Children[i]))
            {
                return true;
            }
        }

        return false;
    }

    private List<string> FindThemes()
    {
        List<string> themes = new List<string>();
        List<string> paths = GetPaths();
        for (int i = 0; i < paths.Count; i++)
        {
            if (paths[i].StartsWith(ThemeFolder, StringComparison.Ordinal) && paths[i].EndsWith(StyleExtension, StringComparison.Ordinal))
            {
                themes.Add(paths[i]);
            }
        }

        if (themes.Remove(FirstTheme))
        {
            themes.Insert(0, FirstTheme);
        }

        return themes;
    }

    private List<string> GetPaths()
    {
        if (_paths == null)
        {
            List<string> listed = new List<string>();
            List(listed);
            listed.Sort(StringComparer.Ordinal);
            _paths = new List<string>(listed.Count);
            for (int i = 0; i < listed.Count; i++)
            {
                // More than one source can have a file of the same path.
                if (i == 0 || listed[i] != listed[i - 1])
                {
                    _paths.Add(listed[i]);
                }
            }
        }

        return _paths;
    }
}
