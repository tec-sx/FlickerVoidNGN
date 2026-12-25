using System.Reflection;

namespace Straylight.Editor.Assets.Blender;

/// <summary>
/// Opens a model of the content (a character's body) in Blender, its <c>.blend</c> beside it, through the round trip script, which
/// exports the model again over itself on every save; the content build imports it anew. The kits' creations come back here.
/// </summary>
public sealed class BlenderRoundTrip
{
    private const string ScriptName = "flickervoid_round_trip.py";

    private readonly IContentManager _content;
    private readonly IBlenderLauncher _launcher;
    private readonly Func<string?> _findBlender;

    public BlenderRoundTrip(IContentManager content, IBlenderLauncher launcher, Func<string?> findBlender)
    {
        _content = content;
        _launcher = launcher;
        _findBlender = findBlender;
    }

    /// <summary>Opens the model at the content path in Blender, and says what happened.</summary>
    public string OpenModel(string modelPath)
    {
        // The round trip exports a .glb over the model, so a model of another format stays as it is.
        if (!modelPath.EndsWith(".glb", StringComparison.OrdinalIgnoreCase))
        {
            return "Only a .glb opens in Blender here: " + Path.GetFileName(modelPath);
        }

        string? blender = _findBlender();
        if (blender is null)
        {
            return "Blender was not found. Install it, or name its program in the " + BlenderLocator.Variable + " environment variable.";
        }

        string model = _content.GetSourcePath(modelPath);
        string blend = Path.ChangeExtension(model, ".blend");
        List<string> arguments = new List<string>();
        if (File.Exists(blend))
        {
            arguments.Add(blend);
        }

        string script = WriteScript();
        arguments.Add("--python");
        arguments.Add(script);
        arguments.Add("--");
        arguments.Add(model);
        arguments.Add(blend);
        if (!_launcher.Launch(blender, arguments))
        {
            return "Blender could not be started from " + blender + ".";
        }

        return "Opened in Blender. Saving " + Path.GetFileName(blend) + " there brings the model back here.";
    }

    /// <summary>Writes the round trip script, kept in the editor, where Blender can read it.</summary>
    private static string WriteScript()
    {
        string temporary = Path.GetTempPath();
        string folder = Path.Combine(temporary, "Straylight");
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, ScriptName);
        Assembly assembly = typeof(BlenderRoundTrip).Assembly;
        using Stream? source = assembly.GetManifestResourceStream(ScriptName);
        if (source is null)
        {
            throw new InvalidOperationException("The editor was built without " + ScriptName + ".");
        }

        using FileStream target = File.Create(path);
        source.CopyTo(target);
        return path;
    }
}
