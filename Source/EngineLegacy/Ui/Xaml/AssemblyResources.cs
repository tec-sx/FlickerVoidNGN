using System.Reflection;

using FlickerVoid.EngineLegacy.Runtime.Content;

namespace FlickerVoid.EngineLegacy.Ui.Xaml;

/// <summary>
/// Lets Noesis read XAML, fonts and images from an assembly's embedded resources, named by their path (<c>Hud/HudView.xaml</c>,
/// <c>Fonts/Rajdhani-Regular.ttf</c>, <c>Images/MapGrid.png</c>), so a game's interface ships inside its assembly, NativeAOT
/// builds included. A project embeds a folder with
/// <c>&lt;EmbeddedResource Include="Assets/**" LogicalName="%(RecursiveDir)%(Filename)%(Extension)" /&gt;</c>. Images named by a
/// file URI are read from the disk, such as a save's picture; a query after the URI (<c>?2</c>) shows a file written again anew.
/// In development the XAML is read from the folder it is written in, and what Noesis made from a file is made again as it is saved.
/// </summary>
public static class AssemblyResources
{
    /// <summary>
    /// The key of the assembly metadata naming the folder an assembly's XAML is written in, which a development build sets
    /// (<c>&lt;AssemblyMetadata Include="XamlSourceFolder" Value="$(MSBuildProjectDirectory)" /&gt;</c>) and a release build leaves out.
    /// </summary>
    public const string SourceFolderKey = "XamlSourceFolder";

    private static XamlFiles? _xaml;
    private static SavedFiles? _saved;

    /// <summary>
    /// Sets Noesis's XAML, font and image providers to read from the assembly, its XAML from the source folder the assembly names
    /// (<see cref="SourceFolderKey"/>) when that folder is there. Start <see cref="NoesisRuntime"/> first.
    /// </summary>
    public static void Use(Assembly assembly)
    {
        string? sourceFolder = SourceFolderOf(assembly);
        Use(assembly, sourceFolder);
    }

    /// <summary>
    /// Sets Noesis's providers to read from the assembly, and its XAML from the source folder first when one is given and is there: a
    /// file there is read in place of the assembly's copy, and <see cref="ReloadSaved"/> has what was made from it made again once it
    /// is saved.
    /// </summary>
    public static void Use(Assembly assembly, string? sourceFolder)
    {
        Resources resources = new(assembly);
        _saved?.Dispose();
        _saved = null;
        string? folder = null;
        if (sourceFolder is not null && Directory.Exists(sourceFolder))
        {
            folder = Path.GetFullPath(sourceFolder);
            _saved = new SavedFiles(folder, IsXaml);
        }

        _xaml = new XamlFiles(resources, folder);
        Noesis.GUI.SetXamlProvider(_xaml);
        Noesis.GUI.SetFontProvider(new FontFiles(resources));
        Noesis.GUI.SetTextureProvider(new ImageFiles(resources));
    }

    /// <summary>
    /// Has Noesis make again, in place, what it made from the XAML files saved in the source folder since the last call: views, the
    /// templates and dictionaries they hold and the application's resources. A view keeps its data context, and a file that does
    /// not parse is logged and leaves things as they were. Call it on the interface's thread, as <see cref="GameUi"/> does each frame.
    /// </summary>
    public static void ReloadSaved()
    {
        if (_saved is null || _xaml is null)
        {
            return;
        }

        IReadOnlyList<string> saved = _saved.Collect();
        foreach (string path in saved)
        {
            _xaml.Reload(path);
        }
    }

    /// <summary>The folder an assembly's metadata names as the one its XAML is written in (<see cref="SourceFolderKey"/>), or null.</summary>
    internal static string? SourceFolderOf(Assembly assembly)
    {
        IEnumerable<AssemblyMetadataAttribute> metadata = assembly.GetCustomAttributes<AssemblyMetadataAttribute>();
        foreach (AssemblyMetadataAttribute entry in metadata)
        {
            if (entry.Key == SourceFolderKey)
            {
                return entry.Value;
            }
        }

        return null;
    }

    /// <summary>The resource name a URI names: its path without a leading slash, a pack prefix or backslashes.</summary>
    internal static string ToName(Uri uri)
    {
        string path = uri.IsAbsoluteUri ? uri.AbsolutePath : uri.OriginalString;
        path = path.Replace('\\', '/');
        const string pack = "pack://application:,,,";
        if (path.StartsWith(pack, StringComparison.Ordinal))
        {
            path = path[pack.Length..];
        }

        return Uri.UnescapeDataString(path.TrimStart('/'));
    }

    /// <summary>
    /// The path of the file a URI names, without the query that tells a picture written again from the last. Noesis hands a file URI
    /// on as it is on Linux (<c>file:///tmp/Picture.png?2</c>) but as a drive's path on Windows (<c>C:/Saves/Picture.png?2</c>), which
    /// <see cref="Uri"/> reads as a file whose name holds the query.
    /// </summary>
    internal static string FilePathOf(Uri file)
    {
        string path = file.LocalPath;
        bool drivePath = !file.OriginalString.StartsWith(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
        int query = path.IndexOf('?', StringComparison.Ordinal);
        if (!drivePath || query < 0)
        {
            return path;
        }

        return path[..query];
    }

    /// <summary>
    /// An assembly's resources by path with forward slashes: MSBuild names them with the build machine's separator, so a resource
    /// embedded on Windows is <c>Views\Shapes.xaml</c>.
    /// </summary>
    private sealed class Resources
    {
        private readonly Assembly _assembly;
        private readonly Dictionary<string, string> _names = new(StringComparer.Ordinal);

        public Resources(Assembly assembly)
        {
            _assembly = assembly;
            foreach (string name in assembly.GetManifestResourceNames())
            {
                _names[name.Replace('\\', '/')] = name;
            }
        }

        public string AssemblyName => _assembly.GetName().Name ?? "";

        public IEnumerable<string> Names => _names.Keys;

        public Stream? Open(string name)
        {
            if (!_names.TryGetValue(name, out string? resource))
            {
                return null;
            }

            return _assembly.GetManifestResourceStream(resource);
        }
    }

    private static bool IsXaml(string path) => path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase);

    /// <summary>The XAML of the assembly, or of the source folder first when there is one.</summary>
    private sealed class XamlFiles(Resources resources, string? folder) : Noesis.XamlProvider
    {
        public override Stream LoadXaml(Uri uri)
        {
            string name = ToName(uri);
            Stream? source = OpenSource(name);
            if (source is not null)
            {
                return source;
            }

            return resources.Open(name) ?? throw new FileNotFoundException($"No XAML named {name} in {resources.AssemblyName}.");
        }

        /// <summary>Has Noesis make again what it made from a file of the source folder, by either name a view may have read it by.</summary>
        public void Reload(string path)
        {
            string relative = Path.GetRelativePath(folder!, path);
            string name = relative.Replace('\\', '/');
            RaiseXamlChanged(new Uri(name, UriKind.Relative));
            RaiseXamlChanged(new Uri("/" + name, UriKind.Relative));
        }

        /// <summary>
        /// The source folder's file of the name, read whole so that an editor saving it again is never kept from it, or null when the
        /// folder has no such file or it can't be read.
        /// </summary>
        private MemoryStream? OpenSource(string name)
        {
            if (folder is null)
            {
                return null;
            }

            string path = Path.Combine(folder, name);
            if (!File.Exists(path))
            {
                return null;
            }

            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                return new MemoryStream(bytes, writable: false);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }

    private sealed class FontFiles(Resources resources) : Noesis.FontProvider
    {
        public override void ScanFolder(Uri folder)
        {
            string prefix = ToName(folder).TrimEnd('/');
            if (prefix.Length > 0)
            {
                prefix += "/";
            }

            foreach (string name in resources.Names)
            {
                if (!name.StartsWith(prefix, StringComparison.Ordinal))
                {
                    continue;
                }

                string file = name[prefix.Length..];
                bool isFont = file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase);
                if (isFont && !file.Contains('/'))
                {
                    RegisterFont(folder, file);
                }
            }
        }

        public override Stream OpenFont(Uri folder, string filename)
        {
            string prefix = ToName(folder).TrimEnd('/');
            string name = prefix.Length > 0 ? $"{prefix}/{filename}" : filename;
            return resources.Open(name) ?? throw new FileNotFoundException($"No font named {name} in {resources.AssemblyName}.");
        }
    }

    private sealed class ImageFiles(Resources resources) : Noesis.FileTextureProvider
    {
        public override Stream OpenStream(Uri filename)
        {
            if (filename.IsAbsoluteUri && filename.IsFile)
            {
                string path = FilePathOf(filename);
                return OpenFile(path)!;
            }

            string name = ToName(filename);
            return resources.Open(name)!;
        }

        /// <summary>The file, or null when it is missing or can't be read, which Noesis logs as an image not found.</summary>
        private static FileStream? OpenFile(string path)
        {
            try
            {
                return File.OpenRead(path);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
