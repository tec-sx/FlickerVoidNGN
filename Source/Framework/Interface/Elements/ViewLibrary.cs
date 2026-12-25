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
    private Dictionary<string, List<string>>? _viewsOfModels;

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
        BringInTheme();
    }

    /// <summary>Goes up as files are read again, so what was made of them is made again.</summary>
    internal int Version { get; private set; }

    /// <summary>
    /// Reads the files again after some were saved, as a game in development does; every screen shows them from its next update on. A
    /// view that is wrong now stays as it was, and what is wrong with it is told.
    /// </summary>
    public void Reload(IReadOnlyList<string> saved)
    {
        Files.Forget();
        Problems.Clear();
        _viewsOfModels = null;
        for (int i = 0; i < saved.Count; i++)
        {
            _broughtIn.Remove(saved[i]);
            if (_pictures != null)
            {
                _pictures.Forget(saved[i]);
            }
        }

        BringInTheme();
        string[] paths = new string[_plans.Count];
        _plans.Keys.CopyTo(paths, 0);
        for (int i = 0; i < paths.Length; i++)
        {
            ViewPlan? plan = Build(paths[i]);
            if (plan != null)
            {
                _plans[paths[i]] = plan;
            }
        }

        Version++;
    }

    /// <summary>A view ready to make elements from, or null when there is none or it is wrong.</summary>
    internal ViewPlan? FindPlan(string path)
    {
        ViewPlan? plan;
        if (_plans.TryGetValue(path, out plan))
        {
            return plan;
        }

        plan = Build(path);
        _plans.Add(path, plan);
        return plan;
    }

    /// <summary>The path of the view made for a kind of model: the one whose file names it, with its namespace or without; null for none.</summary>
    internal string? FindViewFor(ViewModelType type)
    {
        if (_viewsOfModels == null)
        {
            _viewsOfModels = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            List<string> views = Files.GetViews();
            for (int i = 0; i < views.Count; i++)
            {
                AddModel(views[i], _viewsOfModels);
            }
        }

        string name = type.Name.Substring(type.Name.LastIndexOf('.') + 1);
        List<string>? made;
        if (!_viewsOfModels.TryGetValue(type.Name, out made) && !_viewsOfModels.TryGetValue(name, out made))
        {
            Problems.Add("No view is made for " + type.Name + ": a view's first element names its model, model=\"" + name + "\".");
            return null;
        }

        if (made.Count > 1)
        {
            Problems.Add("More than one view is made for " + type.Name + ", " + made[0] + " and " + made[1] + ": a Show says which with its view.");
        }

        return made[0];
    }

    /// <summary>
    /// Whether the texts that have a key are shown longer than they are by a third, as another language may have them: whether they
    /// still fit is seen before there is a translation.
    /// </summary>
    public bool HasLongTexts { get; set; }

    /// <summary>Whether there are words for a key alone.</summary>
    internal bool IsKnown(string key)
    {
        return _texts != null && _texts.Get(key) != key;
    }

    internal string GetText(string key)
    {
        string words = key;
        if (_texts != null)
        {
            words = _texts.Get(key);
        }

        return Lengthen(words);
    }

    internal string GetText(string key, string words)
    {
        if (_texts != null)
        {
            LocalizedText text = new LocalizedText(key, words, null);
            words = _texts.Get(text);
        }

        return Lengthen(words);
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
                if (!FindPicture(source, false, out picture, out size))
                {
                    size = Vector2.Zero;
                }

                return source;
        }
    }

    internal bool FindPicture(object source, bool isTiled, out PaintPicture picture, out Vector2 size)
    {
        picture = default;
        size = Vector2.Zero;
        if (_pictures == null)
        {
            return false;
        }

        try
        {
            return _pictures.Find(source, isTiled, out picture, out size);
        }
        catch (InvalidDataException wrong)
        {
            Problems.Add(wrong.Message);
            return false;
        }
    }

    private string Lengthen(string words)
    {
        if (!HasLongTexts || words.Length == 0)
        {
            return words;
        }

        int more = (words.Length + 2) / 3;
        return string.Concat(words, " ", words.AsSpan(0, more));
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

    private ViewPlan? Build(string path)
    {
        try
        {
            ViewTemplate template = TemplateBuilder.Build(Files, path);
            for (int i = 0; i < template.Files.Count; i++)
            {
                StyleBook? book = Files.FindBook(template.Files[i]);
                if (book != null)
                {
                    BringIn(book);
                }
            }

            return new ViewPlan(template, Styles);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong);
            return null;
        }
    }

    // The model a view's first element names, read without anything else of the view.
    private void AddModel(string path, Dictionary<string, List<string>> views)
    {
        try
        {
            MarkupElement view = Files.GetView(path);
            MarkupAttribute? model = view.Find("model");
            if (model == null || view.Name == "Show")
            {
                return;
            }

            List<string>? made;
            if (!views.TryGetValue(model.Value, out made))
            {
                made = new List<string>();
                views.Add(model.Value, made);
            }

            made.Add(path);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong);
        }
    }

    private void BringInTheme()
    {
        try
        {
            StyleBook theme = Files.GetTheme();
            BringIn(theme);
        }
        catch (MarkupException wrong)
        {
            Problems.Add(wrong);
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
