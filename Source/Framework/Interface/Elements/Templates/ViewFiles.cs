using System;
using System.Collections.Generic;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Styles;

namespace Straylight.Framework.Elements.Templates;

/// <summary>Where the files of views and styles are read from; each is read once until it is said to have changed.</summary>
public abstract class ViewFiles
{
    public const string ViewExtension = ".slview";
    public const string StyleExtension = ".slstyle";

    private readonly Dictionary<string, MarkupElement> _views = new Dictionary<string, MarkupElement>(StringComparer.Ordinal);
    private readonly Dictionary<string, StyleSheet> _sheets = new Dictionary<string, StyleSheet>(StringComparer.Ordinal);
    private readonly Dictionary<string, StyleBook> _books = new Dictionary<string, StyleBook>(StringComparer.Ordinal);
    private readonly List<string> _themes = new List<string>();
    private StyleBook? _theme;

    /// <summary>The styles every view is drawn with, the later having the last word, and their variables, which a later one can change for all.</summary>
    public IReadOnlyList<string> Themes
    {
        get
        {
            return _themes;
        }
    }

    public void AddTheme(string path)
    {
        if (!_themes.Contains(path))
        {
            _themes.Add(path);
            ForgetStyles();
        }
    }

    public void RemoveTheme(string path)
    {
        if (_themes.Remove(path))
        {
            ForgetStyles();
        }
    }

    /// <summary>What a file holds, or null when there is none.</summary>
    public abstract string? ReadText(string path);

    /// <summary>What a file of another kind holds, such as a font, or null when there is none.</summary>
    public abstract byte[]? ReadBytes(string path);

    /// <summary>The paths of all views there are.</summary>
    public abstract IReadOnlyList<string> GetViews();

    /// <summary>The file of the view a tag names, looked for from the folder of the file that uses it, or null.</summary>
    public abstract string? FindView(string tag, string usedIn);

    /// <summary>Reads everything again at its next use.</summary>
    public void Forget()
    {
        _views.Clear();
        _sheets.Clear();
        ForgetStyles();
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
            _theme = new StyleBook(this, _themes, null);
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

    private void ForgetStyles()
    {
        _books.Clear();
        _theme = null;
    }
}
