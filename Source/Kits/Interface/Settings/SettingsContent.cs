using System.ComponentModel;
using Straylight.Framework;
using Straylight.Framework.Interface.UI.Menus;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// A part of the main menu's SETTINGS page, as the old game had it: its groups of rows at the left and, at the right, the card of the
/// row in focus. The rows read their variables back each frame while it shows. A change of a row that asks to be kept, as the window's
/// do, asks whether to keep it, and goes back unless kept within fifteen seconds.
/// </summary>
public sealed class SettingsContent : MenuContent
{
    public const float KeepSeconds = 15;

    private static readonly PropertyChangedEventArgs CardChanged = new PropertyChangedEventArgs(nameof(Card));

    private readonly SettingLine[] _all;
    private readonly string[] _kept;
    private SettingLine? _asked;
    private int _askedIndex;
    private string _askedFrom = string.Empty;

    public SettingsContent(TextManager texts, SettingGroup[] groups)
    {
        Groups = groups;
        SettingLabel = texts.Get(in SettingTexts.Setting);
        CostLabel = texts.Get(in SettingTexts.Cost);
        NeedsLabel = texts.Get(in SettingTexts.Needs);
        WithoutLabel = texts.Get(in SettingTexts.Without);
        int count = 0;
        for (int i = 0; i < groups.Length; i++)
        {
            count += groups[i].Lines.Length;
        }

        _all = new SettingLine[count];
        _kept = new string[count];
        int at = 0;
        for (int i = 0; i < groups.Length; i++)
        {
            SettingLine[] lines = groups[i].Lines;
            for (int j = 0; j < lines.Length; j++)
            {
                _all[at] = lines[j];
                at++;
            }
        }
    }

    public SettingGroup[] Groups { get; }

    public string SettingLabel { get; }

    public string CostLabel { get; }

    public string NeedsLabel { get; }

    public string WithoutLabel { get; }

    /// <summary>How many rows it has; a part with none can't be opened.</summary>
    public int Count
    {
        get
        {
            return _all.Length;
        }
    }

    /// <summary>The row whose card shows: the one in focus last.</summary>
    public SettingLine? Card { get; private set; }

    /// <summary>The row in focus in the view, handed over by its focused item.</summary>
    public object? Focused
    {
        get
        {
            return Card;
        }
        set
        {
            SettingLine? line = value as SettingLine;
            if (line is not null && line != Card)
            {
                Card = line;
                Notify(CardChanged);
            }
        }
    }

    public override void Show()
    {
        for (int i = 0; i < _all.Length; i++)
        {
            _all[i].Refresh();
            _kept[i] = _all[i].Row.Variable.Text;
        }

        if (Card is null && _all.Length > 0)
        {
            Card = _all[0];
            Notify(CardChanged);
        }
    }

    public override void Refresh()
    {
        for (int i = 0; i < _all.Length; i++)
        {
            SettingLine line = _all[i];
            line.Refresh();
            string now = line.Row.Variable.Text;
            if (ReferenceEquals(now, _kept[i]) || string.Equals(now, _kept[i], System.StringComparison.Ordinal))
            {
                continue;
            }

            string before = _kept[i];
            _kept[i] = now;
            if (line.AsksToKeep && _asked is null)
            {
                _asked = line;
                _askedIndex = i;
                _askedFrom = before;
                Ask(new Question(SettingTexts.KeepQuestion, SettingTexts.KeepLine, KeepAsked, GoBackAsked, KeepSeconds));
            }
        }
    }

    private void KeepAsked()
    {
        _asked = null;
    }

    private void GoBackAsked()
    {
        SettingLine? line = _asked;
        _asked = null;
        if (line is null)
        {
            return;
        }

        line.Row.Variable.TrySet(_askedFrom);
        line.Refresh();
        _kept[_askedIndex] = line.Row.Variable.Text;
    }
}
