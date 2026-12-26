using Straylight.Framework.UI.Menus;

namespace Straylight.Kits.Interface.Settings;

/// <summary>
/// A part of the main menu's SETTINGS page: its groups of rows at the left and, at the right, the card of the
/// row in focus. The rows read their variables back each frame while it shows. A change of a row that asks to be kept, as the window's
/// do, asks whether to keep it, and goes back unless kept within fifteen seconds.
/// </summary>
public sealed partial class SettingsContent : MenuContent
{
    public const float KeepSeconds = 15;

    private readonly SettingLine[] _all;
    private readonly string[] _kept;
    private SettingLine? _card;
    private SettingLine? _asked;
    private int _askedIndex;
    private string _askedFrom = string.Empty;

    public SettingsContent(SettingGroup[] groups)
    {
        Groups = groups;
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

    /// <summary>How many rows it has; a part with none can't be opened.</summary>
    public int Count
    {
        get
        {
            return _all.Length;
        }
    }

    /// <summary>The row whose card shows: the one in focus last.</summary>
    public SettingLine? Card
    {
        get
        {
            return _card;
        }
        set
        {
            if (value is not null)
            {
                Set(ref _card, value);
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

        if (_card is null && _all.Length > 0)
        {
            Card = _all[0];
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
