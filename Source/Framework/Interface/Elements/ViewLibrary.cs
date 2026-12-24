using System;
using System.Collections.Generic;
using System.IO;
using System.Numerics;
using Straylight.Framework.Elements.Drawings;
using Straylight.Framework.Elements.Markup;
using Straylight.Framework.Elements.Models;
using Straylight.Framework.Elements.Styles;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Texts;
using Straylight.Framework.Elements.Tree;
using Straylight.Framework.Painting.Fonts;
using Straylight.Framework.Painting.Outlines;
using Straylight.Framework.Painting.Shapes;
using Straylight.Framework.Texts;

namespace Straylight.Framework.Elements;

/// <summary>
/// The views and styles of a game, read from their files when first used, with the fonts, icons and pictures they name. What is wrong
/// with one is told in <see cref="Problems"/>, and the interface goes on without it.
/// </summary>
public sealed class ViewLibrary
{
    /// <summary>The views' files.</summary>
    public readonly ViewFiles Files;

    public readonly ViewProblems Problems = new ViewProblems();

    /// <summary>The outlines of letters, icons and shapes, which what paints the screens draws from.</summary>
    public readonly OutlineTable Outlines;

    internal readonly StyleTable Styles = new StyleTable();
    internal readonly FontLibrary Fonts;
    internal readonly IconLibrary Icons;
    internal readonly ShapeLibrary Shapes;

    private readonly ViewPictures? _pictures;
    private readonly TextManager? _texts;
    private readonly Dictionary<string, ViewPlan?> _plans = new Dictionary<string, ViewPlan?>(StringComparer.Ordinal);
    private readonly List<string> _broughtIn = new List<string>();
    private Dictionary<string, string>? _viewOfModel;

    /// <summary>Reads views from files; pictures and the player's language can be left out where nothing shows them, as in a test.</summary>
    public ViewLibrary(ViewFiles files, OutlineTable outlines, ViewPictures? pictures, TextManager? texts)
    {
        Files = files;
        Outlines = outlines;
        _pictures = pictures;
        _texts = texts;
        Fonts = new FontLibrary(outlines);
        Icons = new IconLibrary(outlines, Problems);
        Shapes = new ShapeLibrary(outlines, Problems);
    }

    /// <summary>Adds a style every view is drawn with, over those before it.</summary>
    public void AddTheme(string path)
    {
        Files.AddTheme(path);
        try
        {
            StyleBook theme = Files.GetTheme();
            BringIn(theme);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong.Message);
        }
    }

    /// <summary>A view ready to make elements from, or null when there is none or it is wrong.</summary>
    internal ViewPlan? FindPlan(string path)
    {
        ViewPlan? plan;
        if (_plans.TryGetValue(path, out plan))
        {
            return plan;
        }

        try
        {
            ViewTemplate template = TemplateBuilder.Build(Files, path);
            for (int i = 0; i < template.Files.Count; i++)
            {
                StyleBook? book = null;
                if (template.Files[i].EndsWith(ViewFiles.ViewExtension, StringComparison.Ordinal))
                {
                    book = Files.FindBook(template.Files[i]);
                }

                if (book != null)
                {
                    BringIn(book);
                }
            }

            plan = new ViewPlan(template, Styles);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong.Message);
        }

        _plans.Add(path, plan);
        return plan;
    }

    /// <summary>The view made for a kind of model: the one whose file names it.</summary>
    internal ViewPlan? FindPlanFor(ViewModelType type)
    {
        if (_viewOfModel == null)
        {
            _viewOfModel = new Dictionary<string, string>(StringComparer.Ordinal);
            IReadOnlyList<string> views = Files.GetViews();
            for (int i = 0; i < views.Count; i++)
            {
                AddModel(views[i], _viewOfModel);
            }
        }

        string? path;
        if (!_viewOfModel.TryGetValue(type.Name, out path))
        {
            Problems.Add("No view is made for " + type.Name + ": a view's first element names its model, model=\"" + type.Name + "\".");
            return null;
        }

        return FindPlan(path);
    }

    internal string GetText(string key)
    {
        if (_texts == null)
        {
            return key;
        }

        return _texts.Get(key);
    }

    internal string GetText(string key, string words)
    {
        if (_texts == null)
        {
            return words;
        }

        LocalizedText text = new LocalizedText(key, words, null);
        return _texts.Get(text);
    }

    /// <summary>What an icon, a shape or a picture is to show and its size, or null for nothing.</summary>
    internal object? FindDrawing(object? source, PlanBinding binding, out Vector2 size)
    {
        size = Vector2.Zero;
        string? words = source as string;
        if (source == null || (words != null && words.Length == 0))
        {
            return null;
        }

        switch (binding.Attribute)
        {
            case ElementAttributeType.Name:
                return FindIcon(words, binding, out size);
            case ElementAttributeType.Path:
                if (words == null)
                {
                    return null;
                }

                ShapePath shape = Shapes.Get(words, binding.Place);
                size = shape.Reach;
                return shape;
            default:
                PaintPicture picture;
                if (_pictures == null || !_pictures.Find(source, out picture, out size))
                {
                    size = Vector2.Zero;
                }

                return source;
        }
    }

    internal bool FindPicture(object source, out PaintPicture picture, out Vector2 size)
    {
        if (_pictures == null)
        {
            picture = default;
            size = Vector2.Zero;
            return false;
        }

        return _pictures.Find(source, out picture, out size);
    }

    private Icon? FindIcon(string? name, PlanBinding binding, out Vector2 size)
    {
        size = Vector2.Zero;
        if (name == null)
        {
            return null;
        }

        Icon? icon = Icons.Find(name);
        if (icon == null)
        {
            Problems.Add(binding.Place, "there is no icon '" + name + "'.");
            return null;
        }

        size = new Vector2(icon.Box);
        return icon;
    }

    // The model a view's first element names, read without anything else of the view.
    private void AddModel(string path, Dictionary<string, string> views)
    {
        try
        {
            MarkupElement view = Files.GetView(path);
            MarkupAttribute? model = view.Find("model");
            if (model != null && view.Name != "Show")
            {
                views[model.Value] = path;
            }
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong.Message);
        }
    }

    // The fonts and icons a style's file names, each file once.
    private void BringIn(StyleBook book)
    {
        for (int i = 0; i < book.Fonts.Count; i++)
        {
            StyleFont font = book.Fonts[i];
            string name = font.Family + " " + font.Weight + " " + font.File;
            if (_broughtIn.Contains(name))
            {
                continue;
            }

            _broughtIn.Add(name);
            AddFont(font);
        }

        for (int i = 0; i < book.Icons.Count; i++)
        {
            StyleDeclaration icons = book.Icons[i];
            if (_broughtIn.Contains(icons.Value))
            {
                continue;
            }

            _broughtIn.Add(icons.Value);
            string? text = Files.ReadText(icons.Value);
            if (text == null)
            {
                throw new MarkupException(icons.Path, icons.Line, icons.Column, "there is no file '" + icons.Value + "'.");
            }

            Icons.Add(text, icons.Value);
        }
    }

    private void AddFont(StyleFont font)
    {
        StyleDeclaration place = font.Declaration;
        byte[]? file = Files.ReadBytes(font.File);
        if (file == null)
        {
            throw new MarkupException(place.Path, place.Line, place.Column, "there is no file '" + font.File + "'.");
        }

        try
        {
            Font read = new Font(file);
            Fonts.Add(font.Family, font.Weight, read);
        }
        catch (InvalidDataException wrong)
        {
            throw new MarkupException(place.Path, place.Line, place.Column, "'" + font.File + "': " + wrong.Message);
        }
    }
}
