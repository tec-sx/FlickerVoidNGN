using Straylight.Framework.Interface.UI.Hud;
using Straylight.Framework.Texts;

namespace Straylight.Kits.Interface.Hud;

/// <summary>What the HUD (Hud/HudView.xaml) binds to: the compass, the notifications and the action area.</summary>
public sealed class HudModel
{
    public HudModel(TextManager texts, NoteQueue notes)
    {
        Compass = new CompassModel(texts);
        Notifications = new NotificationsModel(notes);
        Actions = new ActionsModel();
        Labels = new HudLabels(texts);
    }

    public CompassModel Compass { get; }

    public NotificationsModel Notifications { get; }

    public ActionsModel Actions { get; }

    public HudLabels Labels { get; }
}
