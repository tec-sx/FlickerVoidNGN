using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;

namespace Straylight.Framework.Interface.UI.Views;

/// <summary>
/// Where Noesis reads XAML, fonts and pictures from, for the whole process as Noesis's readers are: the sources added, the newest
/// asked first so a game's file stands in for a kit's of the same path, each source's folder before its assembly. A picture named by
/// a file URI is read from the disk, such as a save's picture, and a query after it (<c>?2</c>) shows a file written again anew.
/// </summary>
internal static class ViewSources
{
    private static readonly Lock Gate = new Lock();
    private static readonly List<ViewSource> Sources = new List<ViewSource>();
    private static readonly List<int> Uses = new List<int>();
    private static readonly List<string> Saved = new List<string>();
    private static XamlFiles? _xaml;

    /// <summary>Hands Noesis its readers; called once, as Noesis starts.</summary>
    public static void Install()
    {
        _xaml = new XamlFiles();
        Noesis.GUI.SetXamlProvider(_xaml);
        Noesis.GUI.SetFontProvider(new FontFiles());
        Noesis.GUI.SetTextureProvider(new PictureFiles());
    }

    /// <summary>
    /// Adds the assembly's files, or makes them newest again with the folder given when it was added before. A new use counts, so a
    /// game made while another of the same code still runs, as the editor's after a Stop, keeps them when the other goes.
    /// </summary>
    public static void Add(Assembly assembly, string? sourceFolder, bool newUse)
    {
        lock (Gate)
        {
            int uses = 0;
            for (int i = 0; i < Sources.Count; i++)
            {
                if (ReferenceEquals(Sources[i].Assembly, assembly))
                {
                    uses = Uses[i];
                    Sources[i].Dispose();
                    Sources.RemoveAt(i);
                    Uses.RemoveAt(i);
                    break;
                }
            }

            Sources.Add(new ViewSource(assembly, sourceFolder));
            if (newUse)
            {
                uses++;
            }

            Uses.Add(uses);
        }
    }

    /// <summary>Takes away one add of the assembly's files, and the files with the last.</summary>
    public static void Remove(Assembly assembly)
    {
        lock (Gate)
        {
            for (int i = 0; i < Sources.Count; i++)
            {
                if (ReferenceEquals(Sources[i].Assembly, assembly))
                {
                    Uses[i] = Uses[i] - 1;
                    if (Uses[i] > 0)
                    {
                        return;
                    }

                    Sources[i].Dispose();
                    Sources.RemoveAt(i);
                    Uses.RemoveAt(i);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Has Noesis make again, in place, what it made from the XAML files saved in a source's folder since the last call: views, the
    /// templates and dictionaries they hold and the theme. A view keeps its data context; a file that does not parse is logged and
    /// leaves things as they were. Returns how many files were saved.
    /// </summary>
    public static int ReloadSaved()
    {
        XamlFiles? xaml = _xaml;
        if (xaml is null)
        {
            return 0;
        }

        Saved.Clear();
        lock (Gate)
        {
            for (int i = 0; i < Sources.Count; i++)
            {
                if (Sources[i].Folder is not null)
                {
                    Sources[i].Folder!.CollectChanges(Saved);
                }
            }
        }

        int count = 0;
        for (int i = 0; i < Saved.Count; i++)
        {
            string path = Saved[i].Replace('\\', '/');
            if (path.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
            {
                xaml.Reload(path);
                count++;
            }
        }

        return count;
    }

    /// <summary>The path a URI names: without a leading slash, a pack prefix or backslashes.</summary>
    public static string ToPath(Uri uri)
    {
        string path = uri.OriginalString;
        if (uri.IsAbsoluteUri)
        {
            path = uri.AbsolutePath;
        }

        path = path.Replace('\\', '/');
        const string Pack = "pack://application:,,,";
        if (path.StartsWith(Pack, StringComparison.Ordinal))
        {
            path = path.Substring(Pack.Length);
        }

        path = path.TrimStart('/');
        return Uri.UnescapeDataString(path);
    }

    /// <summary>
    /// The path of the file a URI names, without the query that tells a picture written again from the last. Noesis hands a file URI
    /// on as it is on Linux (<c>file:///tmp/Picture.png?2</c>) but as a drive's path on Windows (<c>C:/Saves/Picture.png?2</c>), which
    /// <see cref="Uri"/> reads as a file whose name holds the query.
    /// </summary>
    public static string ToFilePath(Uri file)
    {
        string path = file.LocalPath;
        bool drivePath = !file.OriginalString.StartsWith(Uri.UriSchemeFile, StringComparison.OrdinalIgnoreCase);
        int query = path.IndexOf('?', StringComparison.Ordinal);
        if (!drivePath || query < 0)
        {
            return path;
        }

        return path.Substring(0, query);
    }

    private static Stream? OpenXaml(string path)
    {
        lock (Gate)
        {
            for (int i = Sources.Count - 1; i >= 0; i--)
            {
                Stream? source = Sources[i].OpenSource(path);
                if (source is not null)
                {
                    return source;
                }

                Stream? resource = Sources[i].OpenResource(path);
                if (resource is not null)
                {
                    return resource;
                }
            }
        }

        return null;
    }

    private static Stream? OpenResource(string path)
    {
        lock (Gate)
        {
            for (int i = Sources.Count - 1; i >= 0; i--)
            {
                Stream? resource = Sources[i].OpenResource(path);
                if (resource is not null)
                {
                    return resource;
                }
            }
        }

        return null;
    }

    private sealed class XamlFiles : Noesis.XamlProvider
    {
        public override Stream LoadXaml(Uri uri)
        {
            string path = ToPath(uri);
            Stream? stream = OpenXaml(path);
            if (stream is null)
            {
                throw new FileNotFoundException("No source of views holds " + path + ".", path);
            }

            return stream;
        }

        /// <summary>Has Noesis make again what it made from the file, by either name a view may have read it by.</summary>
        public void Reload(string path)
        {
            RaiseXamlChanged(new Uri(path, UriKind.Relative));
            RaiseXamlChanged(new Uri("/" + path, UriKind.Relative));
        }
    }

    private sealed class FontFiles : Noesis.FontProvider
    {
        public override void ScanFolder(Uri folder)
        {
            string prefix = ToPath(folder).TrimEnd('/');
            if (prefix.Length > 0)
            {
                prefix = prefix + "/";
            }

            lock (Gate)
            {
                for (int i = 0; i < Sources.Count; i++)
                {
                    foreach (string name in Sources[i].Names)
                    {
                        if (!name.StartsWith(prefix, StringComparison.Ordinal))
                        {
                            continue;
                        }

                        string file = name.Substring(prefix.Length);
                        bool font = file.EndsWith(".ttf", StringComparison.OrdinalIgnoreCase) || file.EndsWith(".otf", StringComparison.OrdinalIgnoreCase);
                        if (font && file.IndexOf('/') < 0)
                        {
                            RegisterFont(folder, file);
                        }
                    }
                }
            }
        }

        public override Stream OpenFont(Uri folder, string filename)
        {
            string prefix = ToPath(folder).TrimEnd('/');
            string path = filename;
            if (prefix.Length > 0)
            {
                path = prefix + "/" + filename;
            }

            Stream? stream = OpenResource(path);
            if (stream is null)
            {
                throw new FileNotFoundException("No source of views holds the font " + path + ".", path);
            }

            return stream;
        }
    }

    private sealed class PictureFiles : Noesis.FileTextureProvider
    {
        public override Stream OpenStream(Uri filename)
        {
            if (filename.IsAbsoluteUri && filename.IsFile)
            {
                string file = ToFilePath(filename);
                return OpenFile(file)!;
            }

            string path = ToPath(filename);
            return OpenResource(path)!;
        }

        /// <summary>The file, or null when it is missing or can't be read, which Noesis logs as a picture not found.</summary>
        private static FileStream? OpenFile(string path)
        {
            try
            {
                return File.OpenRead(path);
            }
            catch (IOException)
            {
                return null;
            }
            catch (UnauthorizedAccessException)
            {
                return null;
            }
        }
    }
}
