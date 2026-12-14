using FlickerVoid.EngineLegacy.Gameplay.Definitions;
using FlickerVoid.EngineLegacy.Gameplay.Localization;
using FlickerVoid.EngineLegacy.Gameplay.Tags;
using FlickerVoid.EngineLegacy.Platform.Input.Gestures;

namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>An offer as an interactor sees it now, for prompts: whether its conditions hold, the reason shown when they don't, and its uses left.</summary>
public sealed record OfferView(Tag Input, Tag Action, Gesture Gesture, DisplayInfo Display, int Weight, int Uses, bool Available, LocalizedText LockedReason)
{
    public bool CanExecute => Available && Uses != 0;
}
