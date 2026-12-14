namespace FlickerVoid.EngineLegacy.Interaction.Interactors;

/// <summary>A mode on an interactor's stack: the highest priority wins, the latest pushed of equals.</summary>
public readonly record struct InteractorModeEntry(InteractorMode Mode, int Priority, uint PushOrder);
