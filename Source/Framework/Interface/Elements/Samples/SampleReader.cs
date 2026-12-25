using System.Collections.Generic;
using Straylight.Framework.Elements.Templates;
using Straylight.Framework.Elements.Tree;

namespace Straylight.Framework.Elements.Samples;

/// <summary>
/// Gives a view something to show without the game: what its sample says, the JSON file beside it (<c>Items.slsample</c>), or with no
/// such file what the view reads, by its name. What is wrong in a sample is told among the library's problems.
/// </summary>
public sealed class SampleReader
{
    public const string Extension = ".slsample";

    private readonly ViewLibrary _library;
    private readonly List<string> _reading = new List<string>();

    public SampleReader(ViewLibrary library)
    {
        _library = library;
    }

    /// <summary>The method a view ran last, which a sample does nothing for, and how many it ran.</summary>
    public string? Ran { get; internal set; }

    public int Runs { get; internal set; }

    /// <summary>Where a view's sample is.</summary>
    public static string GetPath(string view)
    {
        return view.Remove(view.Length - ViewFiles.ViewExtension.Length) + Extension;
    }

    /// <summary>What a view shows by itself; null for one that is wrong or that only others can use.</summary>
    public SampleModel? Read(string view)
    {
        return Read(view, null);
    }

    // The names are more to read than the view does: what another view asks of the model it has this one show.
    internal SampleModel? Read(string view, List<string>? names)
    {
        ViewPlan? plan = _library.FindPlan(view);
        if (plan == null || _reading.Contains(view))
        {
            return null;
        }

        SampleShape shape = new SampleShape(plan.Template);
        if (names != null)
        {
            for (int i = 0; i < names.Count; i++)
            {
                shape.Add(names[i], SampleUses.None);
            }
        }

        string model = view;
        if (plan.Template.Model != null)
        {
            model = plan.Template.Model;
        }

        SampleType type = new SampleType(model, shape.Names, this);
        string path = GetPath(view);
        string? text = _library.Files.ReadText(path);
        if (text == null)
        {
            return StandIns.Create(shape, type);
        }

        _reading.Add(view);
        SampleFile file = new SampleFile(path, text, shape, type, this, _library);
        SampleModel read = file.Read();
        _reading.RemoveAt(_reading.Count - 1);
        return read;
    }
}
