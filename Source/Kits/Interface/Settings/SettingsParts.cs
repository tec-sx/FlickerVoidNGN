using System;
using System.Collections.Generic;
using System.Globalization;
using Straylight.Engine.Graphics.Windowing;
using Straylight.Engine.Services.Configuration;
using Straylight.Framework;
using Straylight.Framework.Rules;
using Straylight.Framework.Texts;
using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// The parts of the main menu's SETTINGS page: SYSTEM (GRAPHICS, SOUND, LANGUAGE) over the Engine's
/// variables, and CONTROL (KEY BINDINGS) over the player's bindings. Rows whose variables the game lacks, such as the window's in a
/// game without one, are left out, and a part left with none can't be opened. The title's menu and the pause menu share the parts.
/// </summary>
public sealed class SettingsParts
{
    /// <summary>The choices of <c>r.AntiAliasing</c> that DLSS does not draw, where Ray Reconstruction has nothing to do.</summary>
    private static readonly string[] WithoutDlss = new string[] { "Off", "Cmaa2", "Msaa4x" };

    private static readonly string[] Borderless = new string[] { nameof(WindowMode.Borderless) };

    /// <summary>Makes the parts; the key bindings laid out as the game asks.</summary>
    public SettingsParts(Game game, BindingLayout bindings)
    {
        TextManager texts = game.Texts;
        ConfigurationManager configuration = game.Engine.Configuration;
        SettingGroup[] graphics = MakeGraphics(game, configuration, texts);
        Graphics = new SettingsContent(graphics);
        SettingGroup[] sound = MakeSound(configuration, texts);
        Sound = new SettingsContent(sound);
        SettingGroup[] language = MakeLanguage(configuration, texts);
        Language = new SettingsContent(language);
        if (game.Input is not null)
        {
            Tag back = game.Tags.Get(InterfaceKit.BackAction);
            Tag reset = game.Tags.Get(InterfaceKit.DefaultAction);
            KeyBindings = new KeyBindingsContent(game, game.Input, back, reset, bindings);
        }
    }

    public SettingsContent Graphics { get; }

    public SettingsContent Sound { get; }

    public SettingsContent Language { get; }

    /// <summary>KEY BINDINGS; null in a game with no input.</summary>
    public KeyBindingsContent? KeyBindings { get; }

    /// <summary>Makes the page's nodes over the parts: one menu's own, as each menu needs.</summary>
    public MenuNode MakePage()
    {
        MenuNode[] system = new MenuNode[3];
        system[0] = Part(SettingTexts.Graphics, Graphics, Graphics.Count);
        system[1] = Part(SettingTexts.Sound, Sound, Sound.Count);
        system[2] = Part(SettingTexts.Language, Language, Language.Count);
        MenuNode[] control = new MenuNode[1];
        int bindings = 0;
        if (KeyBindings is not null)
        {
            bindings = KeyBindings.Count;
        }

        control[0] = Part(SettingTexts.KeyBindings, KeyBindings, bindings);
        MenuNode[] sections = new MenuNode[2];
        sections[0] = new MenuNode(SettingTexts.System, null, system);
        sections[1] = new MenuNode(SettingTexts.Control, null, control);
        return new MenuNode(SettingTexts.SettingsPage, null, sections);
    }

    private static MenuNode Part(LocalizedText title, MenuContent? content, int rows)
    {
        MenuNode part = new MenuNode(title, content, Array.Empty<MenuNode>());
        part.IsEnabled = rows > 0;
        return part;
    }

    private static SettingGroup[] MakeGraphics(Game game, ConfigurationManager configuration, TextManager texts)
    {
        List<SettingGroup> groups = new List<SettingGroup>();
        List<SettingLine> display = new List<SettingLine>();
        ConfigVariable? mode = configuration.FindVariable("window.Mode");
        if (mode is not null)
        {
            SettingRow row = new SettingRow(mode, SettingTexts.Window, SettingTexts.WindowLine, texts);
            LocalizedText[] names = new LocalizedText[] { SettingTexts.Windowed, SettingTexts.Borderless, SettingTexts.Fullscreen };
            row.NameChoices(names);
            SettingLine line = Line(row, 0, LocalizedText.Empty, LocalizedText.Empty, LocalizedText.Empty);
            line.AsksToKeep = true;
            display.Add(line);
        }

        ConfigVariable? size = configuration.FindVariable("window.Size");
        if (size is not null)
        {
            SettingRow row = new SettingRow(size, SettingTexts.Resolution, SettingTexts.ResolutionLine, texts);
            OfferSizes(game, size, row, texts);
            SettingLine line = new SettingLine(row, 2, SettingTexts.ResolutionCost, LocalizedText.Empty, LocalizedText.Empty, null, mode,
                Borderless);
            line.AsksToKeep = true;
            display.Add(line);
        }

        ConfigVariable? vsync = configuration.FindVariable("r.VSync");
        if (vsync is not null)
        {
            SettingRow row = new SettingRow(vsync, SettingTexts.VSync, SettingTexts.VSyncLine, texts);
            display.Add(Line(row, 0, LocalizedText.Empty, LocalizedText.Empty, SettingTexts.VSyncWithout));
        }

        ConfigVariable? background = configuration.FindVariable(Game.BackgroundVariable);
        if (background is not null)
        {
            SettingRow row = new SettingRow(background, SettingTexts.Background, SettingTexts.BackgroundLine, texts);
            LocalizedText[] names = new LocalizedText[] { SettingTexts.PlaysOn, SettingTexts.Silent, SettingTexts.Paused };
            row.NameChoices(names);
            display.Add(Line(row, 0, LocalizedText.Empty, LocalizedText.Empty, LocalizedText.Empty));
        }

        Add(groups, SettingTexts.Display, display);
        List<SettingLine> light = new List<SettingLine>();
        ConfigVariable? rayTracing = configuration.FindVariable("r.RayTracing");
        if (rayTracing is not null)
        {
            SettingRow row = new SettingRow(rayTracing, SettingTexts.RayTracing, SettingTexts.RayTracingLine, texts);
            light.Add(Line(row, 3, SettingTexts.RayTracingCost, SettingTexts.RayTracingNeeds, SettingTexts.RayTracingWithout));
        }

        ConfigVariable? bounce = configuration.FindVariable("r.LiveProbes");
        if (bounce is not null)
        {
            SettingRow row = new SettingRow(bounce, SettingTexts.BounceLight, SettingTexts.BounceLightLine, texts);
            light.Add(new SettingLine(row, 2, SettingTexts.BounceLightCost, SettingTexts.BounceLightNeeds, SettingTexts.BounceLightWithout,
                rayTracing, null, Array.Empty<string>()));
        }

        Add(groups, SettingTexts.Light, light);
        List<SettingLine> image = new List<SettingLine>();
        ConfigVariable? antiAliasing = configuration.FindVariable("r.AntiAliasing");
        if (antiAliasing is not null)
        {
            SettingRow row = new SettingRow(antiAliasing, SettingTexts.AntiAliasing, SettingTexts.AntiAliasingLine, texts);
            LocalizedText[] names = new LocalizedText[] { SettingTexts.AntiAliasingOff, SettingTexts.Cmaa2, SettingTexts.Msaa4x, SettingTexts.Dlaa, SettingTexts.DlssQuality };
            row.NameChoices(names);
            image.Add(Line(row, 0, SettingTexts.AntiAliasingCost, SettingTexts.AntiAliasingNeeds, SettingTexts.AntiAliasingWithout));
        }

        ConfigVariable? reconstruction = configuration.FindVariable("r.RayReconstruction");
        if (reconstruction is not null)
        {
            SettingRow row = new SettingRow(reconstruction, SettingTexts.RayReconstruction, SettingTexts.RayReconstructionLine, texts);
            image.Add(new SettingLine(row, 1, SettingTexts.RayReconstructionCost, SettingTexts.RayReconstructionNeeds,
                SettingTexts.RayReconstructionWithout, rayTracing, antiAliasing, WithoutDlss));
        }

        Add(groups, SettingTexts.Image, image);
        return groups.ToArray();
    }

    /// <summary>The display's sizes and the window's own, largest first.</summary>
    private static void OfferSizes(Game game, ConfigVariable size, SettingRow row, TextManager texts)
    {
        List<WindowSize> sizes = new List<WindowSize>();
        Window? window = null;
        if (game.Engine.Graphics is not null)
        {
            window = game.Engine.Graphics.Window;
        }

        if (window is not null)
        {
            ReadOnlySpan<WindowSize> display = window.DisplaySizes;
            for (int i = 0; i < display.Length; i++)
            {
                if (!sizes.Contains(display[i]))
                {
                    sizes.Add(display[i]);
                }
            }
        }

        WindowSize current;
        if (WindowSize.TryParse(size.Text, out current) && !sizes.Contains(current))
        {
            sizes.Add(current);
        }

        sizes.Sort(CompareLargestFirst);
        string format = texts.Get(in SettingTexts.Size);
        string[] values = new string[sizes.Count];
        LocalizedText[] names = new LocalizedText[sizes.Count];
        for (int i = 0; i < sizes.Count; i++)
        {
            values[i] = sizes[i].ToString();
            string name = string.Format(CultureInfo.InvariantCulture, format, sizes[i].Width, sizes[i].Height);
            names[i] = new LocalizedText(string.Empty, name, null);
        }

        if (values.Length > 0)
        {
            row.Offer(values, names);
        }
    }

    private static int CompareLargestFirst(WindowSize first, WindowSize second)
    {
        long firstPixels = (long)first.Width * first.Height;
        long secondPixels = (long)second.Width * second.Height;
        int byPixels = secondPixels.CompareTo(firstPixels);
        if (byPixels != 0)
        {
            return byPixels;
        }

        return second.Width.CompareTo(first.Width);
    }

    private static SettingGroup[] MakeSound(ConfigurationManager configuration, TextManager texts)
    {
        List<SettingGroup> groups = new List<SettingGroup>();
        List<SettingLine> volume = new List<SettingLine>();
        AddVolume(volume, configuration, texts, "audio.Master", SettingTexts.Master, SettingTexts.MasterLine);
        Add(groups, SettingTexts.Volume, volume);
        List<SettingLine> score = new List<SettingLine>();
        AddVolume(score, configuration, texts, "audio.Music", SettingTexts.Music, SettingTexts.MusicLine);
        AddVolume(score, configuration, texts, "audio.Ambience", SettingTexts.Ambience, SettingTexts.AmbienceLine);
        Add(groups, SettingTexts.Score, score);
        List<SettingLine> world = new List<SettingLine>();
        AddVolume(world, configuration, texts, "audio.Effects", SettingTexts.Effects, SettingTexts.EffectsLine);
        AddVolume(world, configuration, texts, "audio.Dialogue", SettingTexts.Dialogue, SettingTexts.DialogueLine);
        AddVolume(world, configuration, texts, "audio.Interface", SettingTexts.InterfaceSound, SettingTexts.InterfaceSoundLine);
        Add(groups, SettingTexts.Voices, world);
        return groups.ToArray();
    }

    private static void AddVolume(List<SettingLine> lines, ConfigurationManager configuration, TextManager texts, string name, LocalizedText title, LocalizedText about)
    {
        ConfigVariable? variable = configuration.FindVariable(name);
        if (variable is null)
        {
            return;
        }

        SettingRow row = new SettingRow(variable, title, about, texts);
        row.Minimum = 0;
        row.Maximum = 1;
        row.Step = 0.05f;
        lines.Add(Line(row, 0, LocalizedText.Empty, LocalizedText.Empty, LocalizedText.Empty));
    }

    private static SettingGroup[] MakeLanguage(ConfigurationManager configuration, TextManager texts)
    {
        List<SettingGroup> groups = new List<SettingGroup>();
        ConfigVariable? culture = configuration.FindVariable(TextManager.CultureVariable);
        if (culture is null)
        {
            return groups.ToArray();
        }

        string[] cultures = texts.GetCultures();
        string written = culture.DefaultText;
        int count = 1;
        for (int i = 0; i < cultures.Length; i++)
        {
            if (!string.Equals(cultures[i], written, StringComparison.OrdinalIgnoreCase))
            {
                count++;
            }
        }

        string[] values = new string[count];
        LocalizedText[] names = new LocalizedText[count];
        values[0] = written;
        names[0] = SettingTexts.AsWritten;
        int at = 1;
        for (int i = 0; i < cultures.Length; i++)
        {
            if (string.Equals(cultures[i], written, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            values[at] = cultures[i];
            string name = NameOf(cultures[i]);
            names[at] = new LocalizedText(string.Empty, name, null);
            at++;
        }

        SettingRow row = new SettingRow(culture, SettingTexts.TextLanguage, SettingTexts.TextLanguageLine, texts);
        row.Offer(values, names);
        List<SettingLine> text = new List<SettingLine>();
        text.Add(Line(row, 0, LocalizedText.Empty, LocalizedText.Empty, LocalizedText.Empty));
        Add(groups, SettingTexts.Text, text);
        return groups.ToArray();
    }

    /// <summary>A culture's own name for its language, capitalised: Polski for pl.</summary>
    private static string NameOf(string culture)
    {
        try
        {
            CultureInfo info = CultureInfo.GetCultureInfo(culture);
            string name = info.NativeName;
            if (name.Length == 0)
            {
                return culture;
            }

            string first = name.Substring(0, 1).ToUpper(info);
            string rest = name.Substring(1);
            return first + rest;
        }
        catch (CultureNotFoundException)
        {
            return culture;
        }
    }

    private static SettingLine Line(SettingRow row, int cost, LocalizedText costLine, LocalizedText needs, LocalizedText without)
    {
        return new SettingLine(row, cost, costLine, needs, without);
    }

    private static void Add(List<SettingGroup> groups, LocalizedText title, List<SettingLine> lines)
    {
        if (lines.Count == 0)
        {
            return;
        }

        SettingLine[] array = lines.ToArray();
        groups.Add(new SettingGroup(title, array));
    }
}
